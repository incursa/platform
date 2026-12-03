// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

using Incursa.Platform.Audit;
using Incursa.Platform.Operations;

namespace Incursa.Platform.Provenance;

/// <summary>Identifies earlier evidence and the fingerprint expected for it.</summary>
public sealed record ProvenanceEvidenceReference
{
    /// <summary>Initializes a new evidence reference.</summary>
    public ProvenanceEvidenceReference(AuditEventId evidenceId, OperationFingerprint contentFingerprint)
    {
        if (string.IsNullOrWhiteSpace(evidenceId.Value))
        {
            throw new ArgumentException("Evidence id is required.", nameof(evidenceId));
        }

        ArgumentNullException.ThrowIfNull(contentFingerprint);
        EvidenceId = evidenceId;
        ContentFingerprint = contentFingerprint;
    }

    /// <summary>Gets the referenced audit evidence identifier.</summary>
    public AuditEventId EvidenceId { get; }

    /// <summary>Gets the expected content fingerprint of the referenced evidence.</summary>
    public OperationFingerprint ContentFingerprint { get; }
}
