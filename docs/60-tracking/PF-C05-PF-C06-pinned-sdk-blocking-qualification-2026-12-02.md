---
title: PF-C05 and PF-C06 pinned-SDK blocking-lane qualification
status: bounded local qualification complete
date: 2026-12-02
---

# PF-C05 and PF-C06 pinned-SDK blocking-lane qualification

## Disposition

The repository-pinned .NET SDK `10.0.103` completed the Platform CI-safe
blocking lane on a clean checkout of `incursa/platform` main at
`1d7aebdcad6207726b90306d9f4a3116db9c888c`.

This is local, disconnected behavior evidence only. It does not qualify a
connected PostgreSQL or SQL Server endpoint, the packaged provider candidate,
provider publication or authority transfer, consumer cutover, PF-G3,
production deployment, or ERP readiness. It does not change the blocked
disposition of PF-C05 or PF-C06.

## Execution boundary

The SDK was installed in an isolated task directory and selected through
`DOTNET_ROOT` and `PATH`; no system-wide SDK or workload was installed. The
checkout was detached at the exact main commit above and remained clean after
execution. Repository discovery completed before the build and test runs.

The bounded commands were:

```powershell
pwsh -File .codex/skills/dotnet-repo-discovery/scripts/discover-dotnet-repo.ps1
pwsh -File .codex/skills/dotnet-build-diagnostics/scripts/run-build-diagnostics.ps1
pwsh -File scripts/quality/run-blocking-tests.ps1
```

The same blocking selection was then rerun through the repository test-triage
wrapper, without a second build or restore:

```bash
bash .codex/skills/dotnet-test-triage/scripts/run-test-triage.sh \
  Incursa.Platform.CI.slnx \
  --configuration Release \
  --settings runsettings/blocking.runsettings \
  --no-build --no-restore
```

No Docker engine, database endpoint, provider connection, package publication,
or external infrastructure was used or changed.

## Results

| Check | Result |
| --- | --- |
| Exact SDK | `10.0.103` |
| Normal Release build used by the blocking script | Passed; 0 warnings, 0 errors |
| CI-safe blocking lane | 427 total; 426 passed; 1 declared skip; 0 failed; 15 TRX files |
| Test-triage rerun | Same 427 total; 426 passed; 1 declared skip; 0 failed; failure report says `No failed tests found.` |
| Checkout after execution | Clean |

The declared skip is the source-disabled manual SQL Server schema-export test.
The blocking filter does not override its xUnit `Skip` attribute, and this run
does not count that test as connected SQL Server evidence.

## Strict analyzer debt

The repository build-diagnostics command intentionally enables the strict
analyzer configuration. On the same SDK and commit it failed with 36 analyzer
errors and 0 warnings. Those findings span Platform Access, Caching, Custom
Domains, DNS, PostgreSQL, and SQL Server source, including eight provider
null-validation findings. No finding was suppressed or changed for this run.

The analyzer result is separate debt evidence. The passing normal Release
build and blocking tests do not establish repository-wide analyzer
cleanliness, and this packet does not reclassify the analyzer failures as test
failures.

## Retained receipts

The raw binlog, summaries, TRX files, and triage outputs remain outside Git in
the ignored `artifacts/codex` task directory. The following hashes bind this
record to those retained files:

| Receipt | SHA-256 |
| --- | --- |
| Build-diagnostics summary | `995e7645414d535e8a1a46441ffdae14df10ab5886457a9e1ca0b738d1271eb1` |
| Build-diagnostics binlog | `ee30459928f8ef9a6754d3746135128bd0169960704083208fe866ef47a5ba15` |
| Blocking-lane summary | `a8aefb4076a0766c837fe0b80a8a92a162ad1f2931f91388946b5f58cde3ebfe` |
| Blocking TRX manifest | `665590299a8a8b89441bd65a5a71dbbc3e87c40634983b9fecf445b380b41d3b` |
| Test-triage failure report | `e4795fbdbdceb1d1cfa4ad9a6a948a5f084faea79aecfa713a60162f6dc4abd2` |
| Test-triage empty filter | `7eb70257593da06f682a3ddda54a9d260d4fc514f645237f5ca74b08f8da61a6` |
| Test-triage TRX manifest | `631969c065f4f29d7583ea3b0d01ea49d561443f1fc5b07cd51a3c7f623f5229` |

Each TRX-manifest digest is SHA-256 over UTF-8, LF-terminated lines of
`<lowercase-file-sha256> <filename>`, sorted by filename. Each manifest covers
15 TRX files.

## Remaining gates

- Resolve the strict analyzer findings through separately reviewed code work;
  this qualification neither suppresses nor closes them.
- SQL Server connected conformance still requires its separately authorized
  disposable endpoint and scenario execution.
- Provider candidate qualification, publication, authority transfer, consumer
  cutover, PF-G3, production deployment, and ERP adoption remain separate
  approvals.
