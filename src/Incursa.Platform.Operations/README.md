# Incursa.Platform.Operations

`ITransactionEnlistableOperationStore` is the application-owned durable-operation boundary. It binds an authority scope and caller operation ID to a versioned material-content fingerprint, then retains the terminal outcome. PostgreSQL and SQL Server implementations enlist in a caller-supplied connection and transaction; they never commit or roll back it. This lets an application atomically combine operation admission, its business mutation, authoritative audit, and the retained outcome.

The application still owns fingerprint canonicalization, authorization, tenant/aggregate scope, outcome payload semantics, and retention. An identical retry returns the current or retained record; changed content conflicts. Platform does not impose gap-sensitive numbering, temporal ordering, proposal authorization, or product policy.

`Incursa.Platform.Operations` provides the provider-neutral operation tracking model for long-running workflows, background jobs, and other observable unit-of-work lifecycles.

## What It Owns

- operation identifiers and status models
- tracker and watcher interfaces for progress and events
- snapshot and event contracts for querying current and historical state

## What It Does Not Own

- vendor-specific workflow engines
- orchestration transport layers
- application-specific job definitions

## Related Packages

- `Incursa.Platform.Observability` for event and tag naming conventions
- `Incursa.Platform.Correlation` for cross-boundary correlation
- `Incursa.Platform.Audit` when operation milestones must become immutable audit records

## Typical Use

Use this package to model operation progress and lifecycle state independent of your chosen persistence implementation.
