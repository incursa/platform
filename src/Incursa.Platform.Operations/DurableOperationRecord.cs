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

#pragma warning disable MA0048 // Cohesive durable-operation contract types are kept together.

namespace Incursa.Platform.Operations;

/// <summary>
/// Identifies a durable operation inside an application-owned authority boundary.
/// </summary>
public sealed record DurableOperationKey
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DurableOperationKey"/> record.
    /// </summary>
    /// <param name="authorityScope">Stable tenant, organization, or aggregate authority scope.</param>
    /// <param name="operationId">Caller-supplied operation identifier.</param>
    public DurableOperationKey(string authorityScope, string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authorityScope);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);

        AuthorityScope = authorityScope.Trim();
        OperationId = operationId.Trim();
    }

    /// <summary>Gets the application-defined authority scope.</summary>
    public string AuthorityScope { get; }

    /// <summary>Gets the caller-supplied operation identifier.</summary>
    public string OperationId { get; }
}

/// <summary>
/// Describes the material-content fingerprint bound to a durable operation.
/// </summary>
public sealed record OperationFingerprint
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OperationFingerprint"/> record.
    /// </summary>
    /// <param name="algorithm">Versioned application-selected fingerprint algorithm.</param>
    /// <param name="value">Canonical fingerprint value.</param>
    public OperationFingerprint(string algorithm, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(algorithm);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        Algorithm = algorithm.Trim();
        Value = value.Trim();
    }

    /// <summary>Gets the versioned fingerprint algorithm.</summary>
    public string Algorithm { get; }

    /// <summary>Gets the canonical fingerprint value.</summary>
    public string Value { get; }
}

/// <summary>
/// Describes the lifecycle state of a durable operation record.
/// </summary>
public enum DurableOperationStatus
{
    /// <summary>The operation was admitted but has no terminal outcome.</summary>
    Pending = 0,

    /// <summary>The operation completed successfully.</summary>
    Succeeded = 1,

    /// <summary>The operation failed.</summary>
    Failed = 2,

    /// <summary>The operation was rejected without applying its mutation.</summary>
    Rejected = 3,

    /// <summary>The operation outcome is explicitly uncertain.</summary>
    Unknown = 4,
}

/// <summary>
/// Represents a retained, application-defined terminal outcome.
/// </summary>
public sealed record DurableOperationOutcome
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DurableOperationOutcome"/> record.
    /// </summary>
    /// <param name="status">Terminal operation status.</param>
    /// <param name="code">Stable application-defined outcome code.</param>
    /// <param name="dataJson">Optional bounded, already-redacted JSON outcome.</param>
    public DurableOperationOutcome(DurableOperationStatus status, string code, string? dataJson = null)
    {
        if (status == DurableOperationStatus.Pending)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "A retained outcome must be terminal.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Status = status;
        Code = code.Trim();
        DataJson = dataJson;
    }

    /// <summary>Gets the terminal status.</summary>
    public DurableOperationStatus Status { get; }

    /// <summary>Gets the stable application-defined outcome code.</summary>
    public string Code { get; }

    /// <summary>Gets the optional application-defined JSON outcome.</summary>
    public string? DataJson { get; }
}

/// <summary>
/// Represents the authoritative durable record for an admitted operation.
/// </summary>
public sealed record DurableOperationRecord(
    DurableOperationKey Key,
    OperationFingerprint Fingerprint,
    DurableOperationStatus Status,
    DateTimeOffset AdmittedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DurableOperationOutcome? Outcome);

/// <summary>
/// Describes how an admission attempt was resolved.
/// </summary>
public enum DurableOperationAdmissionKind
{
    /// <summary>A new operation record was created in the caller's transaction.</summary>
    Admitted = 0,

    /// <summary>An identical operation already exists and its current or retained result is returned.</summary>
    Replay = 1,

    /// <summary>The operation identity exists with a different material-content fingerprint.</summary>
    Conflict = 2,
}

/// <summary>
/// Represents the result of durable operation admission.
/// </summary>
public sealed record DurableOperationAdmission(
    DurableOperationAdmissionKind Kind,
    DurableOperationRecord Record);

/// <summary>
/// Persists operation admission and outcomes inside an application-owned database transaction.
/// </summary>
/// <remarks>
/// The caller owns the connection, transaction, business mutation, fingerprint algorithm, and retention policy.
/// Implementations must not commit, roll back, or dispose the supplied transaction.
/// </remarks>
public interface ITransactionEnlistableOperationStore
{
    /// <summary>
    /// Admits an operation or returns the existing record for replay/conflict handling.
    /// </summary>
    Task<DurableOperationAdmission> AdmitAsync(
        DbConnection connection,
        DbTransaction transaction,
        DurableOperationKey key,
        OperationFingerprint fingerprint,
        DateTimeOffset admittedAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a terminal outcome when the supplied key and fingerprint match the admitted record.
    /// </summary>
    Task<DurableOperationRecord> RecordOutcomeAsync(
        DbConnection connection,
        DbTransaction transaction,
        DurableOperationKey key,
        OperationFingerprint fingerprint,
        DurableOperationOutcome outcome,
        DateTimeOffset recordedAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads an operation record using the supplied application-owned transaction.
    /// </summary>
    Task<DurableOperationRecord?> ReadAsync(
        DbConnection connection,
        DbTransaction transaction,
        DurableOperationKey key,
        CancellationToken cancellationToken = default);
}

#pragma warning restore MA0048
