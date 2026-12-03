# Provenance evidence chains

`Incursa.Platform.Provenance` is a composition package. It connects existing Platform identities into a deterministic, provider-neutral evidence chain without creating a competing event, actor, correlation, operation, or fingerprint authority.

## Ownership

| Concept | Authority | Used by provenance as |
| --- | --- | --- |
| Evidence and actor identity | `Incursa.Platform.Audit` | `AuditEventId`, `AuditActor` |
| Logical flow and causation | `Incursa.Platform.Correlation` | `CorrelationContext` |
| Contract identity and version | `Incursa.Platform.Contracts` | `ContractDescriptor` |
| Durable operation identity and content fingerprint | `Incursa.Platform.Operations` | `DurableOperationKey`, `OperationFingerprint` |
| Chain ordering and optimistic revision | `Incursa.Platform.Provenance` | `ProvenanceEvidenceReference`, `ProvenanceRevision`, `ProvenanceChain` |

Idempotency and exactly-once packages continue to govern execution admission and retry behavior. A provenance chain may record the resulting evidence, but it does not claim or complete idempotency keys and does not execute side effects.

## Validation contract

`ProvenanceChain.Create` accepts entries in any enumeration order and returns one root-to-head sequence. A valid chain has:

- exactly one root and no missing predecessor;
- one successor per entry, with no forks or cycles;
- a predecessor reference whose fingerprint matches the supplied predecessor;
- one operation authority scope and one correlation id;
- revisions that increase by exactly one; and
- timestamps that do not move backwards.

The root starts at revision zero. `TryAppend` returns `false` when the caller's expected head revision is stale, which gives persistence adapters a compare-and-swap-style seam without defining a storage-provider contract.

The library compares caller-supplied fingerprints; it does not serialize or hash domain payloads. Applications own canonicalization, algorithm selection, redaction, storage, authorization, retention, and any mapping from a domain event to `AuditEventId`.

## Migration guidance

- Keep existing `AuditEvent`, `AuditEnvelopeV1`, and `CorrelationContext` contracts unchanged.
- Keep existing idempotency and exactly-once keys as execution controls; do not reinterpret them as evidence identifiers.
- Reuse `DurableOperationKey` for the application-owned authority boundary and `OperationFingerprint` for versioned material-content identity.
- Add a `ProvenanceEvidence` record only where a durable evidence chain is needed. Existing audit timelines do not need to be rewritten.
- Persist `ProvenanceRevision` with the chain head when a store uses compare-and-swap or another optimistic-concurrency mechanism.

This model intentionally contains no ERP-specific concepts and no provider-specific persistence contract.
