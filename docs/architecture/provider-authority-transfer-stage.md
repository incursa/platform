# SQL provider authority-transfer stage

Status: staged source; authority transfer incomplete.

This repository now contains a reviewable copy of the Platform provider source,
tests, schema migrations, and migration CLI from
`incursa/integrations-public` commit
`0a9660f251d3ede06eade1a66bc06b056dc0bf2b`. The destination branch started
from `incursa/platform` commit
`3eabc0128013f8dc7e701ef44fa24df3c38fdec5`.

The source inventory is recorded in
`eng/authority-transfer/pf-m3-1-source-manifest.json`. Its 433 entries are
SHA-256 hashes of the source-repository files before the Platform-specific
changes below.

## Intentional Platform changes

- Project package references to Platform packages were replaced with local
  project references.
- Package metadata now names `incursa/platform` as the repository.
- Package dependencies were made explicit under Platform's non-central package
  conventions. Known vulnerable transitive versions found during restore were
  raised to the already-adopted Platform versions.
- All imported provider option and public registration defaults now leave
  runtime schema deployment off. Dedicated regression tests protect those
  defaults.
- The schema migration CLI and provider projects were added to both primary
  solutions.
- The three provider IDs and migration CLI are cataloged as
  `transfer-staged`, `packable=false`, and `publishable=false`. CI enforces that
  hold.
- The migration CLI enum was split into a matching file to satisfy the
  destination repository's analyzer policy.
- Source trailing whitespace and duplicate final blank lines were normalized
  where required by the destination repository's Git whitespace policy. The
  exact resulting 165 changed, 3 added, and 0 removed source-file deltas are
  recorded in `eng/authority-transfer/pf-m3-1-platform-deltas.json`.

## Local verification (2026-11-28)

The repository-pinned .NET SDK `10.0.103` was unavailable. Compatibility
checks used installed SDK `10.0.302`; this does not replace pinned-SDK CI.

- restore of `Incursa.Platform.CI.slnx`: passed with zero vulnerability errors;
- Release build of `Incursa.Platform.CI.slnx`: passed, 48 projects, before the
  analyzer-only file split and new regression tests;
- focused PostgreSQL and SQL Server test-project Release builds after those
  changes: passed with zero warnings and zero errors;
- InMemory provider tests: 44 passed;
- PostgreSQL non-Docker tests: 12 passed;
- SQL Server non-Docker tests: 109 passed, 1 manual test skipped;
- provider transfer publication-hold assertion: passed.

No package was packed or published. No consumer, external configuration,
database, deployment, or old publisher was changed.

## Remaining transfer blockers

This stage does not satisfy PF-M3.1 and does not move release authority.

1. Runtime schema deployment is default-off but explicit opt-in hosted/runtime
   DDL paths still exist. Removing those paths and proving separated runtime
   and migrator identities requires connected SQL Server and PostgreSQL
   qualification; no Docker engine or connected qualification databases are
   available in this environment.
2. The required two-independent-host conformance matrix has not been completed
   against either database engine.
3. The owner must select a never-published package epoch greater than the
   historical `2026.3.9.853` line before these projects can become packable.
4. Candidate hashes, SBOM/provenance, API compatibility, schema upgrade and
   restore evidence do not exist because candidate creation is deliberately
   held at step 3.
5. Confirmed consumers have not been cut over. The old
   `integrations-public` publisher must not be frozen until the candidate and
   consumer rollback evidence exist.
6. Shared-cache ownership remains an explicit owner decision; no distributed
   cache guarantee is claimed.

Merging this stage means only that the exact source and non-destructive safety
precursors are reviewable in the intended destination. It is not authorization
to publish, freeze the old publisher, mutate consumers, deploy, or pass a
portfolio gate.
