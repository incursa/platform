# PF-C21 Valkey connected qualification — 2026-12-01

## Infrastructure receipt

- Proxmox node: `pve-01` through authenticated peer `proxmox.sdn.incursa.com`
- Guest: QEMU VM 131, `valkey-test`, UUID `16fc8f2e-d963-4e5c-b955-877f1a5af9a9`
- Boundary: Debian 13, 2 vCPU, 2 GiB RAM, 20 GiB `vmssd`, manual startup
- Tags: `disposable;nonproduction;valkey-test`
- Endpoint: `192.168.0.111:6380`, TLS only
- NetBox remains separate LXC 116 and was not modified.

The guest runs Valkey 8.1.1 as one standalone node. Persistence is disabled,
`maxmemory` is 512 MiB, eviction is `allkeys-lru`, and the endpoint is limited
to the approved runner CIDR and loopback. Separate `app_a` and `app_b` ACL
identities are limited to their own key/tag namespaces. Credentials and CA
private material remain root-only on the disposable guest.

## Connected qualification receipt

The exact-target qualification verified the VM UUID and hostname before making
destructive service changes. Sanitized result:

```json
{"target":"valkey-test","vmId":131,"endpoint":"192.168.0.111:6380","tls":true,"aclIsolation":true,"clientA":"11","clientB":"12","expiry":true,"invalidation":true,"restartCleared":true,"evictedKeysBefore":0,"evictedKeysAfter":203,"outageObserved":true,"reconstruction":true,"persistence":false,"maxmemoryBytes":536870912,"maxmemoryPolicy":"allkeys-lru","valkeyVersion":"8.1.1","usedMemoryBytes":484040}
```

This establishes two independent client connections, expiration, explicit
invalidation, application ACL isolation, unauthenticated denial, empty-cache
restart behavior, bounded-memory eviction, observed service outage, and
successful reconstruction after recovery. The eviction test temporarily
lowered the runtime memory limit to 16 MiB, observed 203 evictions, restored
512 MiB, and then restarted from the committed 512 MiB configuration.

An independent client on the approved runner address also completed a verified
TLS 1.3 handshake to `192.168.0.111:6380` using the guest CA. The certificate
was `CN=valkey-test`, SHA-256/RSA-PSS, and OpenSSL reported `Verification: OK`.

This is connected standalone test evidence, not a production, HA, failover, or
SLO claim. Nonreconstructible session or coordination data still requires its
own persistence, eviction, availability, and failure policy.
