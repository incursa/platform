// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

using Incursa.Platform.Audit;
using Incursa.Platform.Contracts;
using Incursa.Platform.Correlation;
using Incursa.Platform.Operations;

namespace Incursa.Platform.Provenance;

/// <summary>Composes existing Platform authorities into one evidence-chain entry.</summary>
public sealed record ProvenanceEvidence
{
    /// <summary>Initializes a new evidence-chain entry.</summary>
    public ProvenanceEvidence(
        AuditEventId evidenceId,
        ContractDescriptor contract,
        DateTimeOffset occurredAtUtc,
        AuditActor actor,
        CorrelationContext correlation,
        DurableOperationKey operation,
        OperationFingerprint contentFingerprint,
        ProvenanceRevision revision,
        ProvenanceEvidenceReference? previous = null)
    {
        if (string.IsNullOrWhiteSpace(evidenceId.Value))
        {
            throw new ArgumentException("Evidence id is required.", nameof(evidenceId));
        }

        if (contract == default)
        {
            throw new ArgumentException("Contract descriptor is required.", nameof(contract));
        }

        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(correlation);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(contentFingerprint);

        EvidenceId = evidenceId;
        Contract = contract;
        OccurredAtUtc = occurredAtUtc;
        Actor = actor;
        Correlation = correlation;
        Operation = operation;
        ContentFingerprint = contentFingerprint;
        Revision = revision;
        Previous = previous;
    }

    /// <summary>Gets the audit-owned evidence identifier.</summary>
    public AuditEventId EvidenceId { get; }

    /// <summary>Gets the versioned contract that describes this evidence.</summary>
    public ContractDescriptor Contract { get; }

    /// <summary>Gets when the evidenced action occurred.</summary>
    public DateTimeOffset OccurredAtUtc { get; }

    /// <summary>Gets the audit-owned actor.</summary>
    public AuditActor Actor { get; }

    /// <summary>Gets the correlation-owned flow context.</summary>
    public CorrelationContext Correlation { get; }

    /// <summary>Gets the operations-owned durable identity.</summary>
    public DurableOperationKey Operation { get; }

    /// <summary>Gets the operations-owned material-content fingerprint.</summary>
    public OperationFingerprint ContentFingerprint { get; }

    /// <summary>Gets the optimistic-concurrency revision.</summary>
    public ProvenanceRevision Revision { get; }

    /// <summary>Gets the preceding evidence reference, or <see langword="null" /> for the root.</summary>
    public ProvenanceEvidenceReference? Previous { get; }
}
