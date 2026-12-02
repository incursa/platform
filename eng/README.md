# Engineering Assets

This directory holds monorepo governance and release helpers for `Incursa.Platform`.

## Files

- `package-catalog.json`
  Authoritative project classification and pack/publish allowlist.
- `package-versions.json`
  Authoritative per-package semantic versions for all packable projects.
- `Generate-PackageCatalog.ps1`
  Regenerates the catalog from the current project tree and monorepo classification rules.
- `Initialize-PackageVersions.ps1`
  Bootstraps the package version manifest from the current packable projects and normalizes explicit `<Version>` nodes.
- `Resolve-AffectedProjects.ps1`
  Resolves changed projects and their reverse project-reference dependents.
- `Resolve-VersionPlan.ps1`
  Resolves the package version bump plan for changed packable projects and their packable dependents.
- `Apply-VersionPlan.ps1`
  Applies the resolved version bump plan to the manifest and packable project files.
- `Invoke-PreCommitVersionPlan.ps1`
  Resolves the staged package version plan, applies any required bumps, stages the generated manifest/project updates, and re-validates the staged snapshot.
- `Commit-VersionedChanges.ps1`
  Stages a local snapshot, applies the version plan, validates staged bumps, creates a commit, and can optionally push.
- `Set-PackageVersionBaseline.ps1`
  Sets a one-time baseline semantic version across all packable projects and the version manifest.
- `Pack-PublicPackages.ps1`
  Packs only the allowlisted projects from the catalog, optionally limited to affected projects or one named release group.
- `Test-PackageArtifacts.ps1`
  Validates the metadata and embedded icon/README assets in the actual `.nupkg` artifacts.
- `Test-PackageVersionChanges.ps1`
  Fails when packable project changes are present without corresponding package version bumps.
- `Test-PackageCatalogClassification.ps1`
  Enforces non-packable catalog classifications for repository qualification projects.

## Usage

```powershell
pwsh -File eng/Generate-PackageCatalog.ps1
pwsh -File eng/Resolve-AffectedProjects.ps1 -Base origin/main -Head HEAD
pwsh -File eng/Resolve-VersionPlan.ps1 -Base origin/main -Head HEAD -AsJson
pwsh -File eng/Apply-VersionPlan.ps1 -Base origin/main -Head HEAD
pwsh -File eng/Invoke-PreCommitVersionPlan.ps1
pwsh -File eng/Commit-VersionedChanges.ps1 -Message "Add Stripe billing integration"
pwsh -File eng/Test-PackageCatalogClassification.ps1
pwsh -File eng/Test-PackageVersionChanges.ps1 -Base origin/main -Head HEAD
pwsh -File eng/Set-PackageVersionBaseline.ps1 -Version 6.0.0
pwsh -File eng/Pack-PublicPackages.ps1 -Configuration Release -OutputPath ./nupkgs
pwsh -File eng/Pack-PublicPackages.ps1 -Configuration Release -OutputPath ./nupkgs -AffectedOnly -Base origin/main -Head HEAD
pwsh -File eng/Pack-PublicPackages.ps1 -Configuration Release -OutputPath ./nupkgs -PublishableOnly
pwsh -File eng/Pack-PublicPackages.ps1 -Configuration Release -OutputPath ./nupkgs -PublishableOnly -ReleaseGroup platform
pwsh -File eng/Test-PackageArtifacts.ps1 -PackagePath ./nupkgs -RequireAllPublishable
```

## Release groups

- `platform`: the production libraries and hosting adapters under `src/`
- `test-support`: `Incursa.Platform.TestUtilities`, published for downstream provider test suites
- `observability-tools`: the observability analyzer package
- `prose-tools`: the prose CLI package
- `testdocs-tools`: the TestDocs analyzer and CLI packages

The release workflow publishes exactly one group at a time. A `v*` tag publishes the `platform` group; other groups require a manual workflow dispatch with the matching selection.

## Recommended workflow

1. Enable the local pre-commit hook with `pwsh -File scripts/setup-git-hooks.ps1`.
2. Either run `pwsh -File eng/Apply-VersionPlan.ps1 -Base origin/main -Head HEAD` yourself before review, or let the pre-commit hook run `pwsh -File eng/Invoke-PreCommitVersionPlan.ps1` against the staged snapshot.
3. Review the package/version changes written to `eng/package-versions.json` and the affected `.csproj` files.
4. Commit those version changes alongside the code changes.

## One-command local workflow

Use `pwsh -File eng/Commit-VersionedChanges.ps1 -Message "..."` when you want the repo to:

1. stage the current worktree (`-Source worktree`, the default) or use the existing index (`-Source staged`)
2. resolve and apply the package version plan for the staged snapshot
3. stage the generated manifest and project version updates
4. validate the staged version bumps with `eng/Test-PackageVersionChanges.ps1 -Staged`
5. create the commit
6. optionally push with `-Push`

For a dry run that stops before creating the commit, add `-SkipCommit`.
