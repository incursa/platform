---
title: PF-C20 PostgreSQL test environment evidence
status: connected qualification complete
date: 2026-11-30
---

# PF-C20 PostgreSQL test environment evidence

## Disposition

The reusable `postgres-test` environment is provisioned and connected
qualification passed. This closes the PostgreSQL environment blocker for the
PF-C05/PF-C06 test matrix. It does not qualify SQL Server, authorize package
publication or provider-authority transfer, pass PF-G3, deploy a production
application, or authorize ERP work.

## Infrastructure receipt

| Item | Exact evidence |
| --- | --- |
| Hypervisor | `pve-01`, Proxmox VE 9.2.10 |
| Test guest | VM 127, `postgres-test`, UUID `1f78a166-a620-4372-ae22-8662440b7bf7`, Debian 13 |
| Capacity | 4 vCPU, 8 GiB maximum / 4 GiB balloon minimum |
| PostgreSQL | 18.7 (`18.7-1.pgdg13+5`), data checksums enabled |
| Storage | 20 GiB OS disk plus independent 64 GiB XFS data disk at `/var/lib/postgresql` |
| Backup exclusion | VM 127 is in no scheduled Proxmox backup job; its data disk is explicitly `backup=0` |
| Existing production boundary | VM 1204 remains in `backup-core-local-hdd`; its Proxmox config digest remained `0c3c5113ac9bb210451400068f9d69556f324b8e` before and after provisioning |
| Lifecycle | `onboot=0`; disposable synthetic data; no routine backup |
| Network | direct TLS 5432 and test fault proxy 6543 restricted to the approved runner `/32`; proxy control 8474 listens only on loopback |
| Credentials | root-only guest file, mode 0600; separate lifecycle, migrator, worker A, and worker B passwords; no secret recorded in Git or ClickUp |

Normal database durability remained enabled: `fsync=on`,
`full_page_writes=on`, and `synchronous_commit=on`.

## Connected qualification receipt

The standalone locked .NET runner completed from the approved Codex
workstation against TLS-verified `postgres-test`. It passed:

1. exact target marker, PostgreSQL version, TLS, and durability checks;
2. lifecycle database create and drop;
3. two separate worker processes with distinct PostgreSQL backend processes;
4. migrator DDL plus worker A/worker B DML;
5. runtime DDL denial and maintenance-database access denial;
6. committed-row retention across a PostgreSQL service restart;
7. forced worker connection interruption;
8. downstream commit-ack delay plus connection loss, producing an uncertain
   client outcome while the authoritative committed row remained present.

The migration CLI separately completed the PostgreSQL tenant and control-plane
bundles as `postgres_test_migrator`. The same CLI exited 3 with permission
denied as `postgres_test_worker_a`, proving the runtime identity cannot apply
DDL.

Platform connected results:

| Run | Result |
| --- | --- |
| PR #143 durable commit-boundary filter | 2 passed, 0 failed |
| Full `Incursa.Platform.Postgres.Tests` project | 240 passed, 0 failed, 1 declared skip |
| Schema migration CLI | migrator exit 0; runtime exit 3 with DDL denied |
| Bootstrap validation | `bash -n` and ShellCheck passed on the target guest |
| Repository format/analyzer skill | passed; report at `artifacts/codex/format-report.txt` |

The declared skip is
`MultiDatabaseControlPlaneIntegrationTests.OutboxDispatch_Discovery_MultipleTenants`;
it was already explicitly skipped by the test source and is not reported as a
connected pass.

## Evidence handling

Secret-free TRX, JSON, and command summaries are retained outside Git under
the local `.codex-temp/postgres-test` evidence directory. Credentials are not
part of those receipts.

| Receipt | SHA-256 |
| --- | --- |
| Standalone connected qualification JSON | `18D2F929D6DD6B967FA5CDFA0287B2C535C73DD6F0BE10EA3C8FE33C207B58A4` |
| PR #143 durable-boundary TRX | `8E8F1ABCAFEE10E383E2D4AD03EFA74A627D3A51DEABCBD0F0BF969C6A4A5F17` |
| Full PostgreSQL provider-suite TRX | `5F71032F462DF7184438B46C78936624331C9DC457313F6FE3BED09CC387221F` |
| Migration CLI success summary | `E9F412852C35C815B5062E6F5ABCC5E95C4A78F3C06EA8D8A6A9B512498B5F54` |
| Migration identity result | `40785455A66528FBDF048AB7BE32062FFAF2B2BA71596D0EC6971FA882A2A21C` |
| Bootstrap script | `3BC196D2CDBD836B570644E959036CFBBDF350D92BB3744B0018BDE57A1625E6` |
| Qualification dependency lock | `23C6BDF23A00C0611B0730D71D5025A15FBAA24D8C1174252C052D69CF2BB6CC` |

Reusable provisioning, qualification, fault, reset, and teardown instructions
are in [the PostgreSQL test runbook](../50-runbooks/postgres-test-environment.md).

## Remaining gates

- SQL Server connected qualification remains blocked on its own separately
  authorized disposable endpoint. PostgreSQL does not substitute for it.
- Provider package publication, authority transfer, consumer cutover, PF-G3,
  production deployment, and ERP adoption remain separate approvals.
- The repository-wide build-diagnostics run still reports 35 pre-existing
  strict analyzer findings across unrelated projects. The scoped repository
  format/analyzer skill passed. Connected functional tests used
  `RunAnalyzers=false`; that run is not used to claim full build cleanliness.
