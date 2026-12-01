# PF-C21 optional distributed cache qualification — 2026-11-30

Status: provider-neutral source qualification complete; no shared Valkey service or connected Valkey conformance is claimed.

## Disposition

Platform can provide a small optional cache profile without owning a cache
framework or provider. `Incursa.Platform.Caching` returns the standard .NET
`HybridCache`, consumes an application-selected `IDistributedCache` when one is
registered, and supplies only bounded defaults plus application/environment/
schema key and tag namespacing.

The cache is never authoritative. Business records, authorization grants,
transactions, durable operation outcomes, and authoritative audit evidence
remain in application-owned durable stores. A cache miss, eviction, restart,
or complete cache loss must not corrupt application state.

## Existing evidence and infrastructure

- `incursa/reference-app` `origin/main` at
  `4b3533fce4d94f927ffacfa3618fee31c448b29b` already uses
  `Microsoft.Extensions.Caching.Postgres` through `IDistributedCache`, disables
  runtime table creation, and carries a two-replica PostgreSQL cache-ticket and
  encrypted Data Protection key contract. This remains application-owned
  PostgreSQL evidence, not a new Platform provider.
- The PF-C04 owner record reports the exact PostgreSQL/UI/Debian automated
  slice passed at Reference App PR #6 (`1351d681`). PF-C04 remains blocked on
  unrelated external and manual proof; PF-C21 does not change that status.
- The inspected cluster manifest contains one Valkey deployment as the
  NetBox chart's private dependency: standalone architecture, authentication,
  a 2 GiB Longhorn volume, 50m CPU/128 MiB requests, 500m CPU/512 MiB limits,
  and zero replicas. It is not a general Incursa cache endpoint and must not be
  reused by applications.
- No general shared Valkey service, application endpoint, credential boundary,
  capacity allocation, availability target, or operating owner was found.

Valkey 7.2 and later speaks the Redis 7.2 RESP protocol. Therefore the standard
`Microsoft.Extensions.Caching.StackExchangeRedis` registration is the bounded
.NET provider path to evaluate; Platform does not need a Valkey-specific cache
interface or provider package.

## Qualified profile

| Concern | Qualified boundary |
| --- | --- |
| Abstractions | Applications consume `HybridCache` and/or `IDistributedCache` directly. Platform exposes no competing get/set API. |
| Namespace | Every key/tag contains explicit application, environment, cache-schema version, purpose, and opaque application-owned identity segments. Ambiguous delimiters, whitespace, wildcard tags, and oversized keys are rejected. Sensitive identifiers must be hashed or replaced with opaque IDs before composition. |
| Invalidation | Prefer versioned keys and bounded expiration. `HybridCache.RemoveAsync`/tag invalidation is suitable for reconstructible data, but tag invalidation is logical and does not immediately invalidate other instances' local L1 entries. Strict freshness requires short/disabled L1 use or a source-version key. |
| Expiration | Defaults are five minutes distributed and 30 seconds local. The profile requires positive local expiry no longer than distributed expiry and caps the default distributed expiry at one day. Consumers can use shorter per-entry values. |
| Resources | Default maximum key length is 256 characters and serialized payload is 256 KiB; configurable bounds are 64-1024 characters and 1 KiB-16 MiB. Provider capacity, connection, eviction, and tenant quotas remain infrastructure/application owned. |
| Serialization | `HybridCache` uses its standard serializers. Applications own payload schemas and compatibility, must use immutable DTOs, and should use source-generated/custom serializers where required. Cached payload versions must change when their shape or meaning changes. |
| Outage behavior | `HybridCache` treats distributed read/write failures as misses and reconstructs derived data; this is the approved fail-open path for performance-only data. Direct `IDistributedCache` propagates provider failures and is the approved fail-closed path for deliberately server-side session/ticket coordination. Neither path may silently authorize or mutate business state. |
| Observability | Retain standard HybridCache/provider logs and EventSource counters; monitor provider availability, connection failures, latency, memory/capacity, eviction and expiration. Applications record bounded hit/miss/source-load and reconstruction latency by cache purpose without raw keys, payloads, tenant IDs, or personal data. Readiness must include cache only when the selected data class intentionally fails closed. |

## Source qualification

- `Incursa.Platform.Caching` Release build: zero warnings/errors.
- Tests: 10/10 passed.
- `Incursa.Platform.Caching.6.0.1.nupkg` packed successfully, and the package ID
  was unused in the public NuGet flat-container index when checked on
  2026-11-30. No package was published.
- Tests cover deterministic namespace and bounds, L2 serialization between two
  independent service providers, single-instance stampede protection,
  reconstructible-data behavior during a distributed outage, direct
  `IDistributedCache` fail-closed behavior, and the standard
  StackExchange.Redis registration used for a future Valkey endpoint.
- Provider registration is a disconnected compile/runtime-DI proof only. No
  Valkey command, failover, eviction, restart, network partition, or capacity
  result is claimed.
- Repository baseline restore completed under the installed 10.0.302
  compatibility SDK. The strict repository-wide diagnostic build still fails
  on 35 existing analyzer errors outside `Incursa.Platform.Caching`; the new
  package and its tests pass their strict targeted builds and analyzers.

## Provider disposition

| Profile | Disposition |
| --- | --- |
| Application-owned PostgreSQL | Existing Reference App profile is suitable where the application already owns PostgreSQL and its workload is modest. Keep dedicated migration authority and runtime DDL disabled. |
| Dedicated or shared Valkey | Technically eligible through `Microsoft.Extensions.Caching.StackExchangeRedis`; not selected or connected-qualified because no authorized general service boundary exists. |
| Distributed memory cache | Development/test only. It is process-local and not multi-instance evidence. |

## Genuine decisions remaining for a Valkey qualification

Before connected qualification, infrastructure and application owners must
select and record:

1. dedicated per-application service versus an explicitly governed shared
   service, including tenant/isolation and cost ownership;
2. standalone versus HA topology and the required outage/recovery target;
3. TLS, authentication/ACL, secret delivery, network policy, and rotation;
4. `maxmemory`, eviction policy, per-application quota, connection limits, and
   noisy-neighbor protection;
5. whether persistence is disabled for fully reconstructible data or retained
   only for an explicitly accepted availability objective;
6. metrics/log ownership, alert thresholds, health/readiness semantics, and
   capacity review; and
7. an authorized disposable endpoint for two-client expiry, invalidation,
   restart, eviction, outage, and recovery tests.

The existing NetBox Valkey instance is not a candidate for reuse. No
infrastructure, credentials, provider service, deployment, or production
configuration was changed by PF-C21.

## Primary references

- [.NET HybridCache](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0)
- [.NET distributed caching](https://learn.microsoft.com/aspnet/core/performance/caching/distributed?view=aspnetcore-10.0)
- [Valkey Redis compatibility](https://valkey.io/topics/migration/)
