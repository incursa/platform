// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

using System.Collections.ObjectModel;

namespace Incursa.Platform.Provenance;

/// <summary>Represents a validated, deterministic root-to-head evidence chain.</summary>
public sealed class ProvenanceChain
{
    private ProvenanceChain(IReadOnlyList<ProvenanceEvidence> evidence)
    {
        Evidence = evidence;
    }

    /// <summary>Gets evidence ordered from root to head.</summary>
    public IReadOnlyList<ProvenanceEvidence> Evidence { get; }

    /// <summary>Gets the root evidence.</summary>
    public ProvenanceEvidence Root => Evidence[0];

    /// <summary>Gets the current head evidence.</summary>
    public ProvenanceEvidence Head => Evidence[^1];

    /// <summary>Attempts to append evidence when the caller observed the current head revision.</summary>
    /// <param name="next">Evidence to append.</param>
    /// <param name="expectedHeadRevision">Head revision observed by the caller.</param>
    /// <param name="chain">The appended chain when the expected revision matches.</param>
    /// <returns><see langword="true" /> when the evidence was appended; otherwise, <see langword="false" />.</returns>
    public bool TryAppend(
        ProvenanceEvidence next,
        ProvenanceRevision expectedHeadRevision,
        [NotNullWhen(true)] out ProvenanceChain? chain)
    {
        ArgumentNullException.ThrowIfNull(next);
        if (Head.Revision != expectedHeadRevision)
        {
            chain = null;
            return false;
        }

        chain = Create(Evidence.Append(next));
        return true;
    }

    /// <summary>Creates and validates a linear evidence chain independent of input order.</summary>
    public static ProvenanceChain Create(IEnumerable<ProvenanceEvidence> evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        var entries = evidence.ToArray();
        if (entries.Length == 0)
        {
            throw new ArgumentException("At least one evidence entry is required.", nameof(evidence));
        }

        if (entries.Any(static entry => entry is null))
        {
            throw new ArgumentException("Evidence entries cannot be null.", nameof(evidence));
        }

        var byId = new Dictionary<string, ProvenanceEvidence>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (!byId.TryAdd(entry.EvidenceId.Value, entry))
            {
                throw new ArgumentException($"Duplicate evidence id '{entry.EvidenceId.Value}'.", nameof(evidence));
            }
        }

        var roots = entries.Where(static entry => entry.Previous is null).ToArray();
        if (roots.Length != 1)
        {
            throw new ArgumentException("An evidence chain must contain exactly one root.", nameof(evidence));
        }

        if (roots[0].Revision != new ProvenanceRevision(0))
        {
            throw new ArgumentException("The root evidence revision must be zero.", nameof(evidence));
        }

        var successorById = new Dictionary<string, ProvenanceEvidence>(StringComparer.Ordinal);
        foreach (var entry in entries.Where(static entry => entry.Previous is not null))
        {
            var previous = entry.Previous!;
            if (!byId.TryGetValue(previous.EvidenceId.Value, out var predecessor))
            {
                throw new ArgumentException($"Previous evidence '{previous.EvidenceId.Value}' was not supplied.", nameof(evidence));
            }

            if (predecessor.ContentFingerprint != previous.ContentFingerprint)
            {
                throw new ArgumentException($"Previous evidence fingerprint does not match '{previous.EvidenceId.Value}'.", nameof(evidence));
            }

            if (!successorById.TryAdd(previous.EvidenceId.Value, entry))
            {
                throw new ArgumentException($"Evidence '{previous.EvidenceId.Value}' has more than one successor.", nameof(evidence));
            }
        }

        var ordered = new List<ProvenanceEvidence>(entries.Length);
        var current = roots[0];
        while (true)
        {
            ordered.Add(current);
            if (!successorById.TryGetValue(current.EvidenceId.Value, out var next))
            {
                break;
            }

            ValidateSuccessor(current, next, evidence);
            current = next;
        }

        if (ordered.Count != entries.Length)
        {
            throw new ArgumentException("Evidence entries must form one connected, acyclic chain.", nameof(evidence));
        }

        return new ProvenanceChain(new ReadOnlyCollection<ProvenanceEvidence>(ordered));
    }

    private static void ValidateSuccessor(
        ProvenanceEvidence current,
        ProvenanceEvidence next,
        IEnumerable<ProvenanceEvidence> evidence)
    {
        if (!StringComparer.Ordinal.Equals(current.Operation.AuthorityScope, next.Operation.AuthorityScope))
        {
            throw new ArgumentException("All evidence must share one operation authority scope.", nameof(evidence));
        }

        if (current.Correlation.CorrelationId != next.Correlation.CorrelationId)
        {
            throw new ArgumentException("All evidence must share one correlation id.", nameof(evidence));
        }

        if (next.Revision != current.Revision.Next())
        {
            throw new ArgumentException("Evidence revisions must increase by exactly one.", nameof(evidence));
        }

        if (next.OccurredAtUtc < current.OccurredAtUtc)
        {
            throw new ArgumentException("Evidence timestamps cannot move backwards.", nameof(evidence));
        }
    }
}
