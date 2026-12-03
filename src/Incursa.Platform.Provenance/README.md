# Incursa.Platform.Provenance

This package composes existing Platform authorities into deterministic evidence chains. It does not define a second audit event, actor, correlation identifier, operation identity, or fingerprint model.

Use `ProvenanceEvidence` to link:

- an `AuditEventId` and `AuditActor` from `Incursa.Platform.Audit`;
- a `CorrelationContext` from `Incursa.Platform.Correlation`;
- a `DurableOperationKey` and `OperationFingerprint` from `Incursa.Platform.Operations`; and
- a `ContractDescriptor` from `Incursa.Platform.Contracts`.

`ProvenanceChain.Create` accepts entries in any order and returns a validated root-to-head chain. It rejects missing or mismatched predecessors, forks, cycles, authority-scope changes, correlation changes, skipped revisions, and timestamps that move backwards.

`TryAppend` provides a compare-and-swap-style seam: it appends only when the caller's expected head revision matches the current head. A persistence adapter can use the same revision in its own optimistic-concurrency condition.

Applications remain responsible for canonicalizing content before fingerprinting it, choosing the versioned fingerprint algorithm, storing evidence, authorizing actors, and applying retention policy.
