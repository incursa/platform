---
title: Valkey test environment
status: active runbook
---

# Valkey test environment

valkey-test is the disposable, synthetic-data-only connected qualification
target for the optional Incursa.Platform.Caching profile. It is Proxmox VM
131 on pve-01, separate from the NetBox LXC 116 and its private Valkey
dependency. It is not production or an HA/SLO claim.

The initial topology is one Debian 13 VM, 2 vCPU, 2 GiB RAM, 20 GiB OS disk,
manual startup, TLS-only port 6380, two application ACL identities, 512 MiB
maxmemory, allkeys-lru, and persistence disabled. The endpoint accepts
connections only from the approved runner CIDR and loopback.

Credentials and the CA private key remain root-only under
/etc/incursa/valkey-test. The distributable CA certificate is
/etc/valkey/tls/ca.crt. Do not commit credentials, connection strings, or
private keys.

Provision or repair from the exact authorized VM with
VALKEY_TEST_EXPECTED_UUID, VALKEY_TEST_TARGET_IP, and
VALKEY_TEST_RUNNER_CIDR exported, then run bootstrap-valkey-test.sh with sudo.
The connected qualification script restarts and stops the service and
deliberately drives eviction; run it only after re-verifying VM 131.

Retire the environment only after verifying VM 131 is named valkey-test and
tagged disposable, nonproduction, and valkey-test. Never modify or remove
NetBox LXC 116 as part of this lifecycle.
