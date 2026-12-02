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
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Incursa.Platform;

/// <summary>
/// SQL Server durable operation records enlisted in an application-owned transaction.
/// </summary>
public sealed class SqlDurableOperationStore : ITransactionEnlistableOperationStore
{
    private readonly string qualifiedTable;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlDurableOperationStore"/> class.
    /// </summary>
    public SqlDurableOperationStore(IOptions<SqlOperationOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        qualifiedTable = $"[{options.Value.SchemaName}].[{options.Value.DurableOperationRecordsTable}]";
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
        var sqlConnection = RequireConnection(connection);
        var sqlTransaction = RequireTransaction(transaction, sqlConnection);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(fingerprint);

        var existing = await ReadCoreAsync(sqlConnection, sqlTransaction, key, true, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            var sameFingerprint = StringComparer.Ordinal.Equals(existing.Fingerprint.Algorithm, fingerprint.Algorithm) &&
                StringComparer.Ordinal.Equals(existing.Fingerprint.Value, fingerprint.Value);
            return new DurableOperationAdmission(
                sameFingerprint ? DurableOperationAdmissionKind.Replay : DurableOperationAdmissionKind.Conflict,
                existing);
        }

        var sql = $"""
            INSERT INTO {qualifiedTable}
                (AuthorityScope, OperationId, FingerprintAlgorithm, FingerprintValue, Status, AdmittedAtUtc, UpdatedAtUtc)
            VALUES
                (@AuthorityScope, @OperationId, @FingerprintAlgorithm, @FingerprintValue, @Status, @AdmittedAtUtc, @UpdatedAtUtc);
            """;
        await sqlConnection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                key.AuthorityScope,
                key.OperationId,
                FingerprintAlgorithm = fingerprint.Algorithm,
                FingerprintValue = fingerprint.Value,
                Status = (byte)DurableOperationStatus.Pending,
                AdmittedAtUtc = admittedAtUtc,
                UpdatedAtUtc = admittedAtUtc,
            },
            sqlTransaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        var admitted = new DurableOperationRecord(
            key,
            fingerprint,
            DurableOperationStatus.Pending,
            admittedAtUtc,
            admittedAtUtc,
            null);
        return new DurableOperationAdmission(DurableOperationAdmissionKind.Admitted, admitted);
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
        var sqlConnection = RequireConnection(connection);
        var sqlTransaction = RequireTransaction(transaction, sqlConnection);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(fingerprint);
        ArgumentNullException.ThrowIfNull(outcome);

        var existing = await ReadCoreAsync(sqlConnection, sqlTransaction, key, true, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The durable operation record was not found.");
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
            SET Status = @Status,
                OutcomeCode = @OutcomeCode,
                OutcomeJson = @OutcomeJson,
                UpdatedAtUtc = @UpdatedAtUtc
            WHERE AuthorityScope = @AuthorityScope
              AND OperationId = @OperationId
              AND FingerprintAlgorithm = @FingerprintAlgorithm
              AND FingerprintValue = @FingerprintValue
              AND Status = @PendingStatus;
            """;
        var updated = await sqlConnection.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                key.AuthorityScope,
                key.OperationId,
                FingerprintAlgorithm = fingerprint.Algorithm,
                FingerprintValue = fingerprint.Value,
                Status = (byte)outcome.Status,
                PendingStatus = (byte)DurableOperationStatus.Pending,
                OutcomeCode = outcome.Code,
                OutcomeJson = outcome.DataJson,
                UpdatedAtUtc = recordedAtUtc,
            },
            sqlTransaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (updated != 1)
        {
            throw new InvalidOperationException("The durable operation does not exist or its fingerprint does not match.");
        }

        return await ReadCoreAsync(sqlConnection, sqlTransaction, key, true, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The durable operation record was not found after recording its outcome.");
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
        var sqlConnection = RequireConnection(connection);
        var sqlTransaction = RequireTransaction(transaction, sqlConnection);
        ArgumentNullException.ThrowIfNull(key);
        return await ReadCoreAsync(sqlConnection, sqlTransaction, key, false, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DurableOperationRecord?> ReadCoreAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        DurableOperationKey key,
        bool forUpdate,
        CancellationToken cancellationToken)
    {
        var lockHint = forUpdate ? " WITH (UPDLOCK, HOLDLOCK)" : string.Empty;
        var sql = $"""
            SELECT AuthorityScope, OperationId, FingerprintAlgorithm, FingerprintValue, Status,
                   AdmittedAtUtc, UpdatedAtUtc, OutcomeCode, OutcomeJson
            FROM {qualifiedTable}{lockHint}
            WHERE AuthorityScope = @AuthorityScope AND OperationId = @OperationId;
            """;
        var row = await connection.QuerySingleOrDefaultAsync<OperationRow>(new CommandDefinition(
            sql,
            new { key.AuthorityScope, key.OperationId },
            transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        return row is null ? null : Map(row);
    }

    private static SqlConnection RequireConnection(DbConnection connection)
    {
        return connection as SqlConnection
            ?? throw new ArgumentException("A SqlConnection is required.", nameof(connection));
    }

    private static SqlTransaction RequireTransaction(DbTransaction transaction, SqlConnection connection)
    {
        if (transaction is not SqlTransaction sqlTransaction || !ReferenceEquals(transaction.Connection, connection))
        {
            throw new ArgumentException("A SqlTransaction owned by the supplied connection is required.", nameof(transaction));
        }

        return sqlTransaction;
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
        public byte Status { get; init; }
        public DateTimeOffset AdmittedAtUtc { get; init; }
        public DateTimeOffset UpdatedAtUtc { get; init; }
        public string? OutcomeCode { get; init; }
        public string? OutcomeJson { get; init; }
    }
}
