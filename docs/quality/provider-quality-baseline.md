# Provider Quality Baseline

Provider implementation quality baselines originally moved to
`integrations-public` as part of the repository split. PF-M3.1 now stages the
three Platform providers back into this repository for an evidence-led source
and release-authority transfer.

This `platform` repository carries non-packable transfer-stage copies of:

- `Incursa.Platform.SqlServer`
- `Incursa.Platform.Postgres`
- `Incursa.Platform.InMemory`
- their provider test projects and schema migration CLI

[`incursa/integrations-public`](https://github.com/incursa/integrations-public) remains the listed-release authority unless the PF-M3.1 qualification, consumer-cutover, old-publisher-freeze, and explicit-approval gates transfer that authority. Use
`eng/authority-transfer/pf-m3-1-source-manifest.json` for source lineage and
`docs/architecture/provider-authority-transfer-stage.md` for transfer evidence
and blockers. No distributed provider guarantee follows from source staging.
