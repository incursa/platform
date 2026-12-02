// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Data.Common;
using Dapper;
using Incursa.Platform.Operations;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Incursa.Platform;

/// <summary>
/// PostgreSQL durable operation records enlisted in an application-owned transaction.
/// </summary>
public sealed class PostgresDurableOperationStore : ITransactionEnlistableOperationStore
{
    private readonly string qualifiedTable;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresDurableOperationStore"/> class.
    /// </summary>
    public PostgresDurableOperationStore(IOptions<PostgresOperationOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        qualifiedTable = PostgresSqlHelper.Qualify(
            options.Value.SchemaName,
            options.Value.DurableOperationRecordsTable);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">
    /// <paramref name="transaction"/> is <see langword="null"/>.
    /// </exception>
    public async Task<DurableOperationAdmission> AdmitAsync(
        DbConnection connection,
        DbTransaction transaction,
        DurableOperationKey key,
        OperationFingerprint fingerprint,
        DateTimeOffset admittedAtUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var postgresConnection = RequireConnection(connection);
        var postgresTransaction = RequireTransaction(transaction, postgresConnection);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(fingerprint);

        var insertSql = $"""
            INSERT INTO {qualifiedTable}
                ("AuthorityScope", "OperationId", "FingerprintAlgorithm", "FingerprintValue", "Status", "AdmittedAtUtc", "UpdatedAtUtc")
            VALUES
                (@AuthorityScope, @OperationId, @FingerprintAlgorithm, @FingerprintValue, @Status, @AdmittedAtUtc, @UpdatedAtUtc)
            ON CONFLICT ("AuthorityScope", "OperationId") DO NOTHING;
            """;

        var inserted = await postgresConnection.ExecuteAsync(new CommandDefinition(
            insertSql,
            new
            {
                key.AuthorityScope,
                key.OperationId,
                FingerprintAlgorithm = fingerprint.Algorithm,
                FingerprintValue = fingerprint.Value,
                Status = (short)DurableOperationStatus.Pending,
                AdmittedAtUtc = admittedAtUtc,
                UpdatedAtUtc = admittedAtUtc,
            },
            postgresTransaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        var record = await ReadRequiredForUpdateAsync(
            postgresConnection,
            postgresTransaction,
            key,
            cancellationToken).ConfigureAwait(false);
        var sameFingerprint = StringComparer.Ordinal.Equals(record.Fingerprint.Algorithm, fingerprint.Algorithm) &&
            StringComparer.Ordinal.Equals(record.Fingerprint.Value, fingerprint.Value);

        return new DurableOperationAdmission(
            inserted == 1
                ? DurableOperationAdmissionKind.Admitted
                : sameFingerprint
                    ? DurableOperationAdmissionKind.Replay
                    : DurableOperationAdmissionKind.Conflict,
            record);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">
    /// <paramref name="transaction"/> is <see langword="null"/>.
    /// </exception>
    public async Task<DurableOperationRecord> RecordOutcomeAsync(
        DbConnection connection,
        DbTransaction transaction,
        DurableOperationKey key,
        OperationFingerprint fingerprint,
        DurableOperationOutcome outcome,
        DateTimeOffset recordedAtUtc,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var postgresConnection = RequireConnection(connection);
        var postgresTransaction = RequireTransaction(transaction, postgresConnection);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(fingerprint);
        ArgumentNullException.ThrowIfNull(outcome);

        var existing = await ReadRequiredForUpdateAsync(
            postgresConnection,
            postgresTransaction,
            key,
            cancellationToken).ConfigureAwait(false);
        EnsureFingerprintMatches(existing, fingerprint);
        if (existing.Outcome is not null)
        {
            if (existing.Outcome == outcome)
            {
                return existing;
            }

            throw new InvalidOperationException("The durable operation already has a different terminal outcome.");
        }

        var sql = $"""
            UPDATE {qualifiedTable}
            SET "Status" = @Status,
                "OutcomeCode" = @OutcomeCode,
                "OutcomeJson" = @OutcomeJson,
                "UpdatedAtUtc" = @UpdatedAtUtc
            WHERE "AuthorityScope" = @AuthorityScope
              AND "OperationId" = @OperationId
              AND "FingerprintAlgorithm" = @FingerprintAlgorithm
              AND "FingerprintValue" = @FingerprintValue
              AND "Status" = @PendingStatus;
            """;
        var updated = await postgresConnection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                key.AuthorityScope,
                key.OperationId,
                FingerprintAlgorithm = fingerprint.Algorithm,
                FingerprintValue = fingerprint.Value,
                Status = (short)outcome.Status,
                PendingStatus = (short)DurableOperationStatus.Pending,
                OutcomeCode = outcome.Code,
                OutcomeJson = outcome.DataJson,
                UpdatedAtUtc = recordedAtUtc,
            },
            postgresTransaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (updated != 1)
        {
            throw new InvalidOperationException("The durable operation does not exist or its fingerprint does not match.");
        }

        return await ReadRequiredForUpdateAsync(
            postgresConnection,
            postgresTransaction,
            key,
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">
    /// <paramref name="transaction"/> is <see langword="null"/>.
    /// </exception>
    public async Task<DurableOperationRecord?> ReadAsync(
        DbConnection connection,
        DbTransaction transaction,
        DurableOperationKey key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var postgresConnection = RequireConnection(connection);
        var postgresTransaction = RequireTransaction(transaction, postgresConnection);
        ArgumentNullException.ThrowIfNull(key);
        return await ReadCoreAsync(postgresConnection, postgresTransaction, key, false, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DurableOperationRecord> ReadRequiredForUpdateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        DurableOperationKey key,
        CancellationToken cancellationToken)
    {
        return await ReadCoreAsync(connection, transaction, key, true, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The durable operation record was not found after admission.");
    }

    private async Task<DurableOperationRecord?> ReadCoreAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        DurableOperationKey key,
        bool forUpdate,
        CancellationToken cancellationToken)
    {
        var lockClause = forUpdate ? " FOR UPDATE" : string.Empty;
        var sql = $"""
            SELECT "AuthorityScope", "OperationId", "FingerprintAlgorithm", "FingerprintValue", "Status",
                   "AdmittedAtUtc", "UpdatedAtUtc", "OutcomeCode", "OutcomeJson"
            FROM {qualifiedTable}
            WHERE "AuthorityScope" = @AuthorityScope AND "OperationId" = @OperationId{lockClause};
            """;
        var row = await connection.QuerySingleOrDefaultAsync<OperationRow>(new CommandDefinition(
            sql,
            new { key.AuthorityScope, key.OperationId },
            transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        return row is null ? null : Map(row);
    }

    private static NpgsqlConnection RequireConnection(DbConnection connection)
    {
        return connection as NpgsqlConnection
            ?? throw new ArgumentException("An NpgsqlConnection is required.", nameof(connection));
    }

    private static NpgsqlTransaction RequireTransaction(DbTransaction transaction, NpgsqlConnection connection)
    {
        if (transaction is not NpgsqlTransaction postgresTransaction || !ReferenceEquals(transaction.Connection, connection))
        {
            throw new ArgumentException("An NpgsqlTransaction owned by the supplied connection is required.", nameof(transaction));
        }

        return postgresTransaction;
    }

    private static DurableOperationRecord Map(OperationRow row)
    {
        var status = (DurableOperationStatus)row.Status;
        var outcome = status == DurableOperationStatus.Pending || string.IsNullOrWhiteSpace(row.OutcomeCode)
            ? null
            : new DurableOperationOutcome(status, row.OutcomeCode, row.OutcomeJson);
        return new DurableOperationRecord(
            new DurableOperationKey(row.AuthorityScope, row.OperationId),
            new OperationFingerprint(row.FingerprintAlgorithm, row.FingerprintValue),
            status,
            row.AdmittedAtUtc,
            row.UpdatedAtUtc,
            outcome);
    }

    private static void EnsureFingerprintMatches(DurableOperationRecord record, OperationFingerprint fingerprint)
    {
        if (!StringComparer.Ordinal.Equals(record.Fingerprint.Algorithm, fingerprint.Algorithm) ||
            !StringComparer.Ordinal.Equals(record.Fingerprint.Value, fingerprint.Value))
        {
            throw new InvalidOperationException("The durable operation fingerprint does not match.");
        }
    }

    private sealed class OperationRow
    {
        public string AuthorityScope { get; init; } = string.Empty;
        public string OperationId { get; init; } = string.Empty;
        public string FingerprintAlgorithm { get; init; } = string.Empty;
        public string FingerprintValue { get; init; } = string.Empty;
        public short Status { get; init; }
        public DateTimeOffset AdmittedAtUtc { get; init; }
        public DateTimeOffset UpdatedAtUtc { get; init; }
        public string? OutcomeCode { get; init; }
        public string? OutcomeJson { get; init; }
    }
}
