[CmdletBinding()]
param(
    [string]$CatalogPath = (Join-Path $PSScriptRoot "package-catalog.json")
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = "Stop"

$heldPackageIds = @(
    "Incursa.Platform.InMemory",
    "Incursa.Platform.Postgres",
    "Incursa.Platform.SchemaMigrations.Cli",
    "Incursa.Platform.SqlServer"
)

$catalog = Get-Content -LiteralPath $CatalogPath -Raw | ConvertFrom-Json
$projectsById = @{}
foreach ($project in @($catalog.projects)) {
    $projectsById[[string]$project.packageId] = $project
}

$violations = @()
foreach ($packageId in $heldPackageIds) {
    if (-not $projectsById.ContainsKey($packageId)) {
        $violations += "$packageId is missing from the package catalog."
        continue
    }

    $project = $projectsById[$packageId]
    if ([bool]$project.packable -or [bool]$project.publishable) {
        $violations += "$packageId must remain packable=false and publishable=false during the PF-M3.1 transfer hold."
    }
}

if ($violations.Count -gt 0) {
    $violations | ForEach-Object { Write-Error $_ }
    exit 1
}

Write-Host "Validated PF-M3.1 packing/publication hold for $($heldPackageIds.Count) package IDs."
