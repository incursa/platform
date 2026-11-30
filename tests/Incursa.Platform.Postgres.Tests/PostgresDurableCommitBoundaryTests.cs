// Copyright (c) Incursa
// Licensed under the Apache License, Version 2.0.

using Dapper;
using Incursa.Platform.Audit;
using Incursa.Platform.Operations;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Incursa.Platform.Tests;

[Collection(PostgresCollection.Name)]
[Trait("Category", "Integration")]
[Trait("RequiresDocker", "true")]
public sealed class PostgresDurableCommitBoundaryTests : PostgresTestBase
{
    private readonly PostgresOperationOptions operationOptions = new()
    {
        ConnectionString = string.Empty,
    };

    private readonly PostgresAuditOptions auditOptions = new()
    {
        ConnectionString = string.Empty,
    };

    public PostgresDurableCommitBoundaryTests(ITestOutputHelper output, PostgresCollectionFixture fixture)
        : base(output, fixture)
    {
    }

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync().ConfigureAwait(false);
        operationOptions.ConnectionString = ConnectionString;
        auditOptions.ConnectionString = ConnectionString;
        await DatabaseSchemaManager.EnsureOperationsSchemaAsync(ConnectionString).ConfigureAwait(false);
        await DatabaseSchemaManager.EnsureAuditSchemaAsync(ConnectionString).ConfigureAwait(false);
    }

    /// <summary>Admission, replay, conflict, outcome retention, and rollback share caller-owned transactions.</summary>
    /// <intent>Prove PostgreSQL operation records preserve idempotent application semantics.</intent>
    /// <scenario>Given identical and changed retries plus a rolled-back admission.</scenario>
    /// <behavior>Identical content replays, changed content conflicts, the outcome is retained, and rollback leaves no record.</behavior>
    [Fact]
    public async Task OperationRecord_AdmitsReplaysConflictsAndRollsBack()
    {
        var store = new PostgresDurableOperationStore(Options.Create(operationOptions));
        var key = new DurableOperationKey("org:test/invoice", $"op-{Guid.NewGuid():N}");
        var fingerprint = new OperationFingerprint("sha256-json@v1", "ABC");
        var changed = new OperationFingerprint("sha256-json@v1", "DEF");
        var now = DateTimeOffset.UtcNow;

        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
            var admitted = await store.AdmitAsync(connection, transaction, key, fingerprint, now, TestContext.Current.CancellationToken);
            admitted.Kind.ShouldBe(DurableOperationAdmissionKind.Admitted);
            await store.RecordOutcomeAsync(
                connection,
                transaction,
                key,
                fingerprint,
                new DurableOperationOutcome(DurableOperationStatus.Succeeded, "invoice.created", "{\"invoiceId\":42}"),
                now,
                TestContext.Current.CancellationToken);
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
            var replay = await store.AdmitAsync(connection, transaction, key, fingerprint, now, TestContext.Current.CancellationToken);
            var conflict = await store.AdmitAsync(connection, transaction, key, changed, now, TestContext.Current.CancellationToken);
            replay.Kind.ShouldBe(DurableOperationAdmissionKind.Replay);
            replay.Record.Outcome?.Code.ShouldBe("invoice.created");
            conflict.Kind.ShouldBe(DurableOperationAdmissionKind.Conflict);
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        var rollbackKey = new DurableOperationKey("org:test/invoice", $"rollback-{Guid.NewGuid():N}");
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
            await store.AdmitAsync(connection, transaction, rollbackKey, fingerprint, now, TestContext.Current.CancellationToken);
            await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        }

        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken);
            (await store.ReadAsync(connection, transaction, rollbackKey, TestContext.Current.CancellationToken)).ShouldBeNull();
        }
    }

    /// <summary>Authoritative audit and projection intent roll back with the product mutation.</summary>
    /// <intent>Prove the PF-C06 local audit boundary is transaction-enlistable.</intent>
    /// <scenario>Given a product row, audit envelope, and projection intent written in one transaction that is rolled back.</scenario>
    /// <behavior>No product, local audit, or projection-intent row remains.</behavior>
    [Fact]
    public async Task AuditEnvelope_RollsBackWithProductMutationAndProjectionIntent()
    {
        var writer = new PostgresTransactionEnlistableAuditWriter(Options.Create(auditOptions));
        var eventId = $"evt-{Guid.NewGuid():N}";
        var envelope = CreateEnvelope(eventId);
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await connection.ExecuteAsync("CREATE TABLE IF NOT EXISTS \"infra\".\"ProductMutationProof\" (\"Id\" text PRIMARY KEY);");

        await using (var transaction = await connection.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await connection.ExecuteAsync(
                "INSERT INTO \"infra\".\"ProductMutationProof\" (\"Id\") VALUES (@Id);",
                new { Id = eventId },
                transaction);
            await writer.WriteAsync(
                connection,
                transaction,
                envelope,
                new AuditProjectionIntent("workos"),
                TestContext.Current.CancellationToken);
            await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        }

        (await connection.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM \"infra\".\"ProductMutationProof\" WHERE \"Id\" = @Id;",
            new { Id = eventId })).ShouldBe(0);
        (await connection.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM \"infra\".\"AuditEnvelopes\" WHERE \"EventId\" = @Id;",
            new { Id = eventId })).ShouldBe(0);
        (await connection.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM \"infra\".\"AuditProjectionIntents\" WHERE \"EventId\" = @Id;",
            new { Id = eventId })).ShouldBe(0);
    }

    private static AuditEnvelopeV1 CreateEnvelope(string eventId)
    {
        const string json = """
            {"schemaVersion":"incursa.audit.v1","eventId":"__EVENT_ID__","occurredAtUtc":"2026-11-29T20:00:00Z","summary":"Invoice created","actor":{"type":"user","id":"user-1"},"organization":{"id":"org-1"},"product":{"id":"billing","environment":"test"},"action":{"name":"invoice.create","version":1},"targets":[{"type":"invoice","id":"invoice-42","role":"primary"}],"outcome":{"status":"success"},"correlation":{"correlationId":"request-42"},"provenance":{"producer":"billing","authorityKind":"local-audit-store","authorityStore":"billing-db","recordedAtUtc":"2026-11-29T20:00:00Z"},"sensitivity":{"classification":"internal","containsPersonalData":false,"redactionPolicy":"billing.audit@v1"},"visibility":{"audience":"organization","exportable":true},"governance":{"retentionPolicy":"billing.retention@v1","deletionPolicy":"billing.deletion@v1","exportPolicy":"billing.export@v1","incidentAccessPolicy":"billing.incident@v1"},"attributes":{}}
            """;
        return AuditEnvelopeV1.Parse(json.Replace("__EVENT_ID__", eventId, StringComparison.Ordinal));
    }
}
