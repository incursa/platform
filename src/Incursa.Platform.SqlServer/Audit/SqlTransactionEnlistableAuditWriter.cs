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
using Incursa.Platform.Audit;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Incursa.Platform;

/// <summary>
/// Writes authoritative audit envelopes and projection intent using a caller-owned SQL Server transaction.
/// </summary>
public sealed class SqlTransactionEnlistableAuditWriter : ITransactionEnlistableAuditWriter
{
    private readonly string envelopesTable;
    private readonly string intentsTable;

    /// <summary>Initializes a new instance of the writer.</summary>
    public SqlTransactionEnlistableAuditWriter(IOptions<SqlAuditOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        envelopesTable = $"[{options.Value.SchemaName}].[{options.Value.AuditEnvelopesTable}]";
        intentsTable = $"[{options.Value.SchemaName}].[{options.Value.AuditProjectionIntentsTable}]";
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">
    /// <paramref name="transaction"/> is <see langword="null"/>.
    /// </exception>
    public async Task WriteAsync(
        DbConnection connection,
        DbTransaction transaction,
        AuditEnvelopeV1 envelope,
        AuditProjectionIntent? projectionIntent = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var sqlConnection = connection as SqlConnection
            ?? throw new ArgumentException("A SqlConnection is required.", nameof(connection));
        if (transaction is not SqlTransaction sqlTransaction || !ReferenceEquals(transaction.Connection, connection))
        {
            throw new ArgumentException("A SqlTransaction owned by the supplied connection is required.", nameof(transaction));
        }

        ArgumentNullException.ThrowIfNull(envelope);
        var envelopeSql = $"""
            INSERT INTO {envelopesTable} (EventId, OccurredAtUtc, OrganizationId, EnvelopeJson)
            VALUES (@EventId, @OccurredAtUtc, @OrganizationId, @EnvelopeJson);
            """;
        await sqlConnection.ExecuteAsync(new CommandDefinition(
            envelopeSql,
            envelope,
            sqlTransaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (projectionIntent is null)
        {
            return;
        }

        var intentSql = $"""
            INSERT INTO {intentsTable} (EventId, Sink, Status, AttemptCount, CreatedAtUtc, AvailableAtUtc)
            VALUES (@EventId, @Sink, 0, 0, @CreatedAtUtc, @AvailableAtUtc);
            """;
        await sqlConnection.ExecuteAsync(new CommandDefinition(
            intentSql,
            new
            {
                envelope.EventId,
                projectionIntent.Sink,
                CreatedAtUtc = envelope.RecordedAtUtc,
                AvailableAtUtc = envelope.RecordedAtUtc,
            },
            sqlTransaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
    }
}
