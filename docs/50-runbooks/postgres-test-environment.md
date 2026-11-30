---
title: PostgreSQL test environment
status: active runbook
---

# PostgreSQL test environment

## Purpose and boundary

`postgres-test` is the reusable disposable PostgreSQL environment for connected
provider, migration, concurrency, recovery, and fault-injection testing. It is
synthetic-data-only. It is not a staging copy of a production database and must
not receive production credentials, backups, or business data.

The current instance is Proxmox VM 127 on `pve-01`. It is separate from the
central PostgreSQL VM 1204. Restart, connection interruption, and
commit-acknowledgement tests are allowed only after both the VM identity check
and the explicit `postgres-test` destructive-test confirmation pass.

## Current topology

| Item | Value |
| --- | --- |
| Guest | Debian 13 VM 127, hostname `postgres-test` |
| PostgreSQL | 18.x from the PostgreSQL Apt repository |
| OS disk | 20 GiB `vmssd` volume |
| Data disk | 64 GiB `vmssd` volume, mounted at `/var/lib/postgresql`, Proxmox `backup=0` |
| Direct TLS endpoint | VM address, port 5432 |
| Fault-proxy TLS endpoint | VM address, port 6543 |
| Fault-proxy API | loopback only, port 8474 |
| Startup | manual (`onboot=0`) |
| Routine backup | none; VM 127 is not a member of any scheduled Proxmox backup job |

The lack of routine backup is a lifecycle choice, not a durability shortcut.
`fsync`, `full_page_writes`, and `synchronous_commit` remain on, WAL remains
enabled, the data disk uses XFS, and PostgreSQL data checksums are enabled.

## Identities and secrets

The bootstrap creates separate credentials for:

- `postgres_test_lifecycle`: creates and removes disposable databases;
- `postgres_test_migrator`: owns application schemas and applies migrations;
- `postgres_test_worker_a` and `postgres_test_worker_b`: runtime-only workers;
- `postgres_test_runtime`: non-login role holding runtime DML grants.

Credentials are generated on the guest and stored only in
`/etc/incursa/postgres-test/credentials.env`, owned by `root:root` with mode
0600. Do not place that file, a connection string, or a password in Git,
ClickUp, logs, shell history, or a test result. The test CA certificate is safe
to distribute; its private key remains root-only on the disposable guest.

## Provision or repair

The bootstrap is intended for a newly authorized Debian VM with exactly one
empty 64 GiB data disk. It refuses an unexpected hostname, VM UUID, disk count,
disk size, or root disk.

```bash
export POSTGRES_TEST_RUNNER_CIDR='<approved-runner-ip>/32'
export POSTGRES_TEST_TARGET_IP='<postgres-test-ip>'
export POSTGRES_TEST_VM_UUID='<authorized-vm-uuid>'
export POSTGRES_TEST_HOSTNAME='postgres-test'
sudo --preserve-env=POSTGRES_TEST_RUNNER_CIDR,POSTGRES_TEST_TARGET_IP,POSTGRES_TEST_VM_UUID,POSTGRES_TEST_HOSTNAME \
  bash scripts/testing/postgres-test/bootstrap-postgres-test.sh
```

The script is idempotent for the same target. It configures TLS, SCRAM,
least-privilege roles, the positive server marker
`incursa.test_target=postgres-test`, a runner-IP firewall rule, and Toxiproxy
2.13.0 after verifying the published SHA-256 digest.

If the VM or runner address changes, rerun the bootstrap with the newly
authorized address and CIDR. Do not broaden `pg_hba.conf` or the nftables rule
to compensate for an address-management problem.

## Connected qualification

Export secrets from a protected external secret source into process-scoped
environment variables. Do not echo them. Required names are:

```text
POSTGRES_TEST_LIFECYCLE_PASSWORD
POSTGRES_TEST_MIGRATOR_PASSWORD
POSTGRES_TEST_WORKER_A_PASSWORD
POSTGRES_TEST_WORKER_B_PASSWORD
POSTGRES_TEST_HOST
POSTGRES_TEST_CA_FILE
POSTGRES_TEST_FAULT_SSH
POSTGRES_TEST_EXPECTED_TARGET=postgres-test
POSTGRES_TEST_ENABLE_DESTRUCTIVE=postgres-test
```

Then run the locked standalone qualification tool:

```powershell
dotnet restore scripts/testing/postgres-test/qualification/PostgresTestQualification.csproj --locked-mode
dotnet run --project scripts/testing/postgres-test/qualification/PostgresTestQualification.csproj -c Release --no-restore
```

The tool proves TLS and durability settings, lifecycle create/drop, two
independent worker processes and PostgreSQL backends, migration/runtime
separation, cross-database denial, restart recovery, forced connection loss,
and an uncertain commit acknowledgement whose authoritative row is retained.

To run the Platform PostgreSQL suite against this endpoint, set a protected
`INCURSA_POSTGRES_TEST_ADMIN_CONNECTION_STRING` for the lifecycle identity and
set `INCURSA_POSTGRES_TEST_EXPECTED_TARGET=postgres-test`. The fixture rejects
any server that does not report the exact `incursa.test_target` marker. It
tracks and drops every database it creates.

```powershell
dotnet test tests/Incursa.Platform.Postgres.Tests/Incursa.Platform.Postgres.Tests.csproj \
  -c Release -p:RunAnalyzers=false
```

`RunAnalyzers=false` is limited to this connected functional run while the
repository-wide pre-existing strict analyzer backlog is reported separately.
It must not be used to claim analyzer cleanliness.

## Fault controls

Fault controls require authenticated SSH and an exact confirmation argument:

```bash
sudo /usr/local/sbin/postgres-test-fault --confirm postgres-test status
sudo /usr/local/sbin/postgres-test-fault --confirm postgres-test restart
sudo /usr/local/sbin/postgres-test-fault --confirm postgres-test terminate-workers
sudo /usr/local/sbin/postgres-test-fault --confirm postgres-test ack-delay
sudo /usr/local/sbin/postgres-test-fault --confirm postgres-test proxy-down
sudo /usr/local/sbin/postgres-test-fault --confirm postgres-test proxy-reset
```

The script checks the hostname and VM UUID before every action. It controls
only `postgresql@18-main`, test worker backends, and the test-only proxy.

## Reset and teardown

Prefer a lifecycle-owned scratch database for an individual run and drop it
afterward. The external Platform fixture does this automatically. A full reset
must be followed by the migration CLI using `postgres_test_migrator`; runtime
identities must continue to fail DDL.

To retire the environment, first verify VM 127 is still named `postgres-test`,
export any non-secret evidence, stop it, and remove only VM 127 and its attached
volumes through the normal Proxmox lifecycle. Never change or delete VM 1204,
its data disks, pgBackRest storage, or its backup-job membership as part of this
test lifecycle.
