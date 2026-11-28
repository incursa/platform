# Platform Scope Boundary

`platform` is intentionally scoped to the common Platform package family. Keep this repository focused on abstractions, shared models, orchestration, hosting adapters, the three governed Platform providers, and tooling. Vendor integration adapters remain outside this repository.

## In scope

- durable-processing primitives and orchestration
- reusable cross-cutting capabilities such as access, audit, correlation, custom domains, DNS, email, health, modularity, operations, storage, and webhooks
- hosting adapters and repo-agnostic ASP.NET Core glue
- shared analyzers, helper CLIs, and provider-neutral test utilities
- the PF-M3.1-governed `Incursa.Platform.InMemory`, `Incursa.Platform.Postgres`, and `Incursa.Platform.SqlServer` authority-transfer sources, tests, and migration CLI
- staging code in `incubating/` when it is not yet ready for the public package surface

## Out of scope

- concrete vendor API adapters
- vendor-specific storage and database implementation packages other than the three PF-M3.1-governed Platform providers
- provider-specific tests and smoke hosts unrelated to the governed Platform provider family
- customer-specific or proprietary integrations

## Placement rules

- if the code can be explained without naming a provider, it probably belongs here
- if the code is one of the three governed Platform provider implementations, follow PF-M3.1; otherwise move concrete provider and vendor translations to `integrations-public` or `integrations-private`
- if classification is unclear, keep the shared abstraction here and document the unresolved boundary in the split notes

## Release guardrails

- all projects default to `IsPackable=false` and `GeneratePackageOnBuild=false`
- only catalog-allowlisted projects in `eng/package-catalog.json` can be packed or published
- the PF-M3.1 provider and migration-CLI IDs remain non-packable and non-publishable until the transfer gates and explicit approval are evidenced
- `incubating/` remains non-packable and non-publishable by default
