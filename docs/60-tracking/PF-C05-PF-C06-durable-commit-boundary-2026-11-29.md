# PF-C05 / PF-C06 durable commit boundary — 2026-11-29

Status: source-qualified candidate; connected provider qualification and publication remain held.

## Qualified source capabilities

- `ITransactionEnlistableOperationStore` binds application authority scope plus caller operation ID to a versioned material-content fingerprint. It atomically admits, detects identical replay, rejects changed-content reuse, and retains one immutable terminal outcome in a caller-owned transaction.
- PostgreSQL and SQL Server adapters require the provider connection and its active transaction. They do not open, commit, roll back, or dispose the application transaction.
- `AuditEnvelopeV1` accepts the portfolio `incursa.audit.v1` local-authority shape and exposes event, organization, occurrence, and local-recording coordinates.
- `ITransactionEnlistableAuditWriter` stores the authoritative envelope and optional durable projection intent in the same caller transaction. The sink is application-defined; WorkOS is not authoritative and is not called by this layer.
- Dedicated PostgreSQL and SQL Server migrations create durable operation, authoritative audit, and projection-intent tables. The migration CLI path includes the new schemas.
- Provider runtime schema deployment remains off by default and now fails closed unless the host explicitly identifies itself as `Development`. Production schema activation uses the dedicated migration CLI and migration identity.
- Seven staged-provider strict analyzer findings were corrected without suppressing provider analysis: PostgreSQL/SQL Server cancellation-token ordering, PostgreSQL scheduler ordering, SQL Server string matching, and cryptographic retry jitter.

## Consumer readiness boundary

| Consumer | Ready provider primitive | Consumer-owned behavior retained |
| --- | --- | --- |
| Numbering | scoped operation identity, versioned fingerprint, atomic reservation/issuance outcome, retry replay | scope binding, ordinary gap tolerance, and any legally/operationally gap-sensitive policy |
| Effective-Dated Data | per-history authority scope, immutable fingerprint admission, retained outcome, caller transaction | bitemporal semantics, history ordering, correction lineage, optimistic concurrency, and historical query meaning |
| Change Sets | target-owned fingerprint/precondition admission, atomic application/outcome/audit boundary | proposal semantics, target authorization, mutation rules, and conflict interpretation |

No product adapter or release is claimed complete until it maps its own contracts and proves connected behavior.

## Qualification evidence

- Release builds: `Incursa.Platform.Postgres` and `Incursa.Platform.SqlServer` each pass with zero warnings/errors.
- Focused tests: Operations 7/7; Audit 6/6; PostgreSQL schema activation 2/2; SQL Server schema activation 2/2.
- Provider test projects compile, including the staged PostgreSQL connected commit-boundary tests for replay, changed-content conflict, retained outcome, rollback, and atomic mutation/audit/projection intent.
- Formatting/analyzer workflow passes; the provider-transfer publication guard passes for all four held package IDs.
- A package-only `net10.0` consumer restored and built with zero warnings/errors against the held local candidate. Its lock file resolves all ten referenced Incursa libraries to `2026.11.29-pfc05.1`, and the candidate migration tool installed and returned `--help` successfully.
- The stricter repository-wide diagnostic build still reports 27 unrelated pre-existing analyzer errors outside the staged providers after the seven provider findings were removed.
- A broad provider-test attempt confirmed the current environment has no Docker endpoint: PostgreSQL produced 13 static passes and 12 fixture failures; SQL Server produced 110 static passes, one skip, and 18 fixture failures. These are infrastructure failures, not connected conformance evidence.

## Provider conformance disposition

- PostgreSQL connected, two-instance, crash/restart, uncertain-commit, lease/fencing, migration-interruption, runtime-DDL identity, and tenant-isolation evidence remains owned by PF-C20. No authorized endpoint or credentials are present here.
- SQL Server connected qualification remains explicitly deferred by the owner. SQL Server source and migrations compile, but no connected guarantee is claimed.
- Therefore PF-C05, PF-C06, and PF-G3 remain open. No ERP readiness or implementation is implied.

## Immutable candidate preparation

The unused qualification epoch `2026.11.29-pfc05.1` was checked against the public NuGet flat-container index on 2026-11-29 for `Incursa.Platform.InMemory`, `Incursa.Platform.Postgres`, and `Incursa.Platform.SqlServer`; it does not exist and is greater than historical `2026.3.9.853`.

An immutable, non-published 11-package closure was constructed from source commit `4c2e0e08cb01c3f29d11692ab67c0289071a5273`. `artifacts/provider-candidates/2026.11.29-pfc05.1/manifest.json` records every package SHA-256, exact dependency coordinates, repository commit, SDK, and both holds. `artifacts/provider-candidates/2026.11.29-pfc05.1/sbom.spdx.json` records the candidate package-level SPDX evidence. The local consumer proof covers the three provider packages and migration CLI from this closure.

These ignored qualification artifacts are retained in the qualification worktree, not a package feed. Connected schema/restore/rollback evidence is still absent, so this is a prepared candidate rather than a releasable provider epoch. The catalog remains `transfer-staged`, `packable: false`, and `publishable: false`; construction does not authorize publication or authority transfer.

## Remaining owner and infrastructure gates

1. Independent exact-head review and required checks for Platform record PR #142 before merge.
2. PF-C20 authorized isolated PostgreSQL target and secrets, followed by the full connected two-instance/failure suite.
3. Later explicit authorization to resume SQL Server connected qualification.
4. Connected upgrade/restore/rollback and runtime/migrator identity proof for the immutable provider candidate.
5. Consumer adapter reviews and product-owned governance/authorization/retention decisions.
6. Old-publisher freeze, consumer cutover, new-authority approval, and publication approval as separate reviewed actions.
