---
title: PF-C05 and PF-C06 durable provider qualification
status: blocked qualification record
date: 2026-11-29
---

# PF-C05 and PF-C06 durable provider qualification

## Connected PostgreSQL update — 2026-11-30

PF-C20 provisioned the isolated reusable `postgres-test` VM and removed the
PostgreSQL endpoint blocker described in this 2026-11-29 snapshot. The complete
PostgreSQL provider test project passed 240 tests with one declared skip; the
PR #143 durable commit-boundary filter passed 2/2; the dedicated migration
identity succeeded; runtime DDL failed as required; and the standalone runner
proved two independent worker processes, restart recovery, forced connection
loss, and uncertain commit acknowledgement with a retained authoritative row.

Exact infrastructure and evidence receipts are in
[`PF-C20-postgres-test-evidence-2026-11-30.md`](PF-C20-postgres-test-evidence-2026-11-30.md).
SQL Server connected qualification, provider publication/authority transfer,
consumer cutover, PF-G3, production deployment, and ERP adoption remain
separate gates. The sections under **Original 2026-11-29 snapshot** preserve
the earlier state and do not override this later bounded PostgreSQL result.

## Disposition

The independently eligible source-transfer and disconnected qualification work
is complete. The later bounded PF-C20 PostgreSQL qualification linked above is
also complete; no SQL Server connected conformance claim is made. PF-C05
remains blocked, PF-C06 remains blocked on PF-C05, and this record does not pass
PF-G3 or authorize publication, provider-authority transfer, consumer cutover,
live migration, deployment, retention-policy change, or ERP work.

The accepted portfolio boundary is unchanged: each application owns its
database, schema, migration, authorization, and authoritative data;
PostgreSQL is the default for new applications; SQL Server remains supported;
runtime identities do not receive DDL authority; and WorkOS is a secondary
projection of product-local authoritative audit evidence.

## Original 2026-11-29 snapshot

The sections below preserve the state observed before PF-C20 supplied the
bounded connected PostgreSQL evidence. They remain useful for source lineage,
disconnected results, and the decisions that were open at that time. Statements
about unavailable endpoints or unexecuted PostgreSQL tests are historical; the
linked PF-C20 record governs the later PostgreSQL qualification claim.

### Exact source and authority state

| Item | Exact evidence | Disposition |
| --- | --- | --- |
| Portfolio authority | `incursa/portfolio-architecture` `origin/main` at `4d020e5350f28e32dfacf86a0bbf0540d5590506` | Accepted ADRs and PF-C00/PF-C18 ledgers remain authoritative. |
| Platform candidate source | `incursa/platform` `origin/main` at `7ff2d703a434972dd246cde5bfe40f0a14ec6a35` (PR 141) | Provider source is staged, not release authority. |
| Imported provider source | `incursa/integrations-public` `0a9660f251d3ede06eade1a66bc06b056dc0bf2b`; 433-file SHA-256 manifest | Source lineage is recorded in `eng/authority-transfer/pf-m3-1-source-manifest.json`. |
| Platform deltas | 165 changed, 3 added, 0 removed source files | Intentional deltas are recorded in `eng/authority-transfer/pf-m3-1-platform-deltas.json`. |
| Publication boundary | `Incursa.Platform.InMemory`, `Incursa.Platform.Postgres`, `Incursa.Platform.SqlServer`, and `Incursa.Platform.SchemaMigrations.Cli` are `transfer-staged`, `packable=false`, `publishable=false` | `eng/Test-ProviderTransferPublicationHold.ps1` passed for all four IDs. |
| Release convention | `incursa/.github@504e571525d2f8def5a452938296c5ee6e7968dd` | PF-C18 immutable construction/promotion convention; no provider candidate may bypass the existing hold or authority-transfer sequence. |

`integrations-public` remains the listed-release authority until the accepted
PF-M3.1 cutover sequence is complete. Platform must use a never-published epoch
greater than historical `2026.3.9.853`; no epoch is selected here.

### Qualification executed on 2026-11-29

The host had .NET SDK `10.0.302` but not pinned SDK `10.0.103`. The same
documented compatibility SDK used by the transfer stage was therefore used for
the following refresh against the merged tree:

| Check | Result |
| --- | --- |
| `dotnet build Incursa.Platform.CI.slnx -c Release --no-restore` | Passed; 0 warnings, 0 errors. |
| InMemory tests, excluding `RequiresDocker=true` | 44 passed. |
| PostgreSQL tests, excluding `RequiresDocker=true` | 12 passed. |
| SQL Server tests, excluding `RequiresDocker=true` | 109 passed, 1 manual schema-export test skipped. |
| Provider transfer publication hold | Passed for 4 IDs. |
| Repository strict analyzer diagnostic | Failed with 34 existing analyzer errors: 7 in staged PostgreSQL/SQL Server source and 27 in other Platform projects. This is analyzer-hardening debt, not connected provider evidence. |

Retained local evidence:

- build summary SHA-256 `09D25C9C950312DCF0A1240A6F2C147B588B4CA71514435C18490D9A90DED96E`;
- build binlog SHA-256 `0F5960F120F934C0E9A10A0F371695C7A9418623F2B67F716C1E0B0F7BA2DC65`;
- InMemory TRX SHA-256 `0BACB6BC3157FE935CAAB8A618008BC721DC51E758227F9DB184E3CE018B532E`;
- PostgreSQL TRX SHA-256 `901FFA36AF72AF2F300A823B9423B39D3892B9C77FB0B3ACF5CA68AE6EAC94DA`;
- SQL Server TRX SHA-256 `2DB1E2D19AD0123353CCFF6162DB2ADD145779552803580D5D3BFDD60139FEA6`.

The test-triage shell wrapper could not run because this Windows host has no
WSL distribution. Equivalent provider commands produced the retained TRX
files directly.

### Provider capability disposition at that snapshot

| Capability | Current source state | Qualification disposition |
| --- | --- | --- |
| Inbox and outbox | PostgreSQL and SQL Server implementations contain transactional enqueue/claim/ack/abandon/fail/reap behavior, retry state, leases, and dead-letter paths. | Present and covered by connected test source; not requalified against a database here. |
| Durable operation identity | Operations and queue identifiers exist. | No reusable business-operation ledger binding identity, fingerprint, retained outcome, and application mutation in one transaction is qualified. |
| Idempotency and changed-content conflict | `IIdempotencyStore` exposes `TryBeginAsync`, `CompleteAsync`, and `FailAsync`. | Insufficient by itself for Numbering, Effective-Dated Data, or Change Sets: it stores neither a canonical fingerprint nor the original typed outcome. Application-owned adapters need a durable operation record. |
| Leases and fencing | Both SQL providers implement database-backed owner tokens, expiry, renewal, and increasing fencing tokens; scheduler stores accept lease context. | Existing connected tests are mapped, but two independently hosted workers, stale-worker rejection after failover, and restart evidence are not qualified. |
| Retry and recovery | Inbox/outbox retry, reap, cleanup, and poison paths exist. | Crash-before-commit, crash-after-commit, ambiguous acknowledgement, duplicate delivery, provider restart, and outage recovery remain unproved in the required two-host matrix. |
| Cancellation and uncertain outcomes | APIs accept cancellation; Change Sets and Numbering contracts preserve unknown/uncertain outcomes at the consumer layer. | No provider-wide proof shows cancellation cannot erase a committed outcome or cause unsafe re-execution. |
| Clock skew | Lease code uses database time for durable ownership and monotonic scheduling helpers exist. | No two-host independent wall-clock-skew run was executed. |
| Schema and migration | Runtime/provider option and public registration defaults are now `EnableSchemaDeployment=false`; a separate migration CLI supports PostgreSQL and SQL Server. | Explicit runtime DDL opt-in paths still exist. Restricted runtime identity, dedicated migrator identity, interrupted migration, compatibility, backup, and restore are not connected-qualified. |
| Tenant isolation | Stores can be routed by configured database/store key. | Configuration routing is not proof of authenticated organization isolation. No cross-tenant negative connected test was executed. |
| Audit and provenance | Provider audit rows and anchors are durable within each writer's own transaction. | Not PF-C06 conforming; see below. |
| Shared cache | No provider-neutral distributed-cache ownership contract or conformance suite exists. | Explicit owner decision required; no shared-cache guarantee is claimed. |

InMemory remains a deterministic single-process semantic provider only. Its
passing tests are not evidence for cross-process transactions or coordination.

### Connected endpoint state at that snapshot

This machine exposed no Docker or Podman command, no PostgreSQL or SQL Server
service, no provider connection configuration, and no authorized disposable
database target. Consequently none of the following is claimed for either
provider: concurrent admission by two independent hosts, duplicate retry,
changed-content conflict, rollback, crash before/after commit, ambiguous
commit outcome, lease expiry/fencing, outbox redelivery, provider restart,
migration interruption, unauthorized runtime DDL, or tenant isolation.

The repository contains many Docker-backed tests for inbox, outbox, leases,
schedulers, schema consistency, audit, and multi-database routing. Their
existence is reusable implementation evidence, but running none of them is not
equivalent to connected conformance, and several required PF-M3.1 failure
scenarios do not yet have an explicit two-host test.

### Consumer integration readiness

PF-C18 records the released coordinates as `Incursa.Numbering 0.1.0-alpha.1`,
`Incursa.EffectiveDatedData 0.1.0-rc.1`, and
`Incursa.ChangeSets 0.1.0-preview.1`. Their current default branches were
reviewed at `a93f89798ddfa2a55e44d0f9ba3fb261fd2f8d1f`,
`965dc9ad2586f6eb47b140fd6081bb9e92207782`, and
`8c0d4ff474bc2c281fb2ee8c4b42b8310e175e4d`, respectively.

| Consumer | Ready contract | Required application-owned durable adapter |
| --- | --- | --- |
| Numbering | Scope, series, period, immutable subject, policy version, operation key, reservation/issuance lifecycle, replay/conflict, and uncertain-commit semantics are explicit. | One transaction must bind operation identity and canonical fingerprint to sequence allocation/reservation, lifecycle outcome, local audit, and optional outbox. Ordinary gap-tolerant/no-reuse is the supported first profile. Gap-sensitive issuance remains opt-in and requires separately approved policy; Platform must not impose it globally. |
| Effective-Dated Data | The bounded engine defines operation ID/fingerprint, change-set ID, expected per-history stream version, immutable revisions, correction lineage, replay, and bitemporal queries. | Persist history stream/version, immutable revisions, replay record/tombstone, and complete projection atomically; enforce optimistic concurrency and precision; index recorded/effective coordinates. Temporal semantics and query rules stay in Effective-Dated Data, not Platform. |
| Change Sets | Proposal-only release defines deterministic values, proposal identity, baseline verification, preconditions, and conflict reporting. | The target product separately authorizes execution, checks the current target baseline, applies mutations atomically where the target permits, records a durable outcome including `Unknown`, writes local audit/projection intent, and reconciles ambiguous outcomes before retry. A proposal never authorizes itself. |

The existing Platform idempotency API is not a substitute for these consumer
operation ledgers. Reusable Platform value is currently limited to generic
queue, lease, migration, health, correlation, and provider mechanics after
their authority and connected qualification complete. Consumer schemas,
business transitions, authorization, retention, and recovery policies remain
product-owned.

### PF-C06 authoritative local audit

The accepted `incursa.audit.v1` envelope requires actor, canonical
organization, product/environment, versioned action, targets, outcome,
correlation, provenance, sensitivity, visibility, and governance policy
references. Current `Incursa.Platform.Audit.AuditEvent` contains event/time,
name/message, outcome, anchors, optional JSON, actor, and correlation only.

Current PostgreSQL and SQL Server audit writers open their own connection and
transaction. They can atomically write an audit event and its anchors, but
cannot enlist an application mutation and projection intent in the same
product-owned transaction through the public contract. They also do not store
the complete v1 envelope. No organization-scoped list/export authorization,
redaction policy, governance policy, durable WorkOS projection queue/cursor,
dead-letter/replay, or WorkOS-outage proof is present.

Therefore PF-C06 cannot truthfully adopt the current writer as an
authoritative application audit boundary. The next design review must choose
either a transaction-enlistable application-owned audit adapter or an accepted
durable journal/cursor contract after PF-C05 supplies the qualified provider
boundary. WorkOS remains non-authoritative.

### Blockers and owner decisions at that snapshot

1. Provide authorized disposable PostgreSQL and SQL Server targets, or an
   approved CI environment, capable of two independent application hosts and
   controlled restart/network/commit-acknowledgement fault injection.
2. Decide whether runtime DDL opt-in APIs are removed from production
   registration or retained only behind an explicit development/migration
   boundary; prove runtime denial and dedicated migrator success for both
   providers.
3. Implement and retain the missing two-host matrix: admission races,
   fingerprint conflicts, rollback, ambiguous commit, crash/reap/failover,
   stale fencing, retry/dead-letter/redelivery, restart, migration interruption,
   schema compatibility, and tenant isolation.
4. Select the bounded shared-cache owner/mechanism or explicitly exclude
   distributed cache from PF-M3.1.
5. Select a never-published provider package epoch greater than
   `2026.3.9.853`; then construct one immutable candidate using PF-C18
   conventions and retain hashes, manifest, dependency closure, SBOM,
   provenance, API/schema compatibility, upgrade, backup/restore, and rollback
   evidence without publishing.
6. Cut over every confirmed consumer to exact candidate pins, prove
   application migration and rollback, freeze only the transferred IDs at the
   old publisher, and open the new publisher only through separate reviewed
   approvals.
7. Resolve the seven staged-provider strict-analyzer findings before calling
   the candidate fully analyzer-clean; disposition the unrelated Platform
   findings separately.
8. After PF-C05, approve the transaction-enlistable audit/journal design and
   product-owned retention, deletion, export, redaction, and incident-access
   policies before PF-C06 adoption testing.

These are release/cutover prerequisites, not permission to execute production
mutations. PF-G3 and ERP readiness remain separate owner decisions.
