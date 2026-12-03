[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path,
    [string]$OutputPath = (Join-Path $PSScriptRoot "package-catalog.json")
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = "Stop"

function Normalize-RelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    $normalized = $Path -replace "\\", "/"
    if ($normalized.StartsWith("./", [System.StringComparison]::Ordinal) -or $normalized.StartsWith(".\", [System.StringComparison]::Ordinal)) {
        return $normalized.Substring(2)
    }

    return $normalized
}

# Keep generated catalog output independent of the machine or worktree path.
$ExistingRepoSourcePath = "."

function Get-RelativePath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$FullPath
    )

    return Normalize-RelativePath ([System.IO.Path]::GetRelativePath($RepoRoot, $FullPath))
}

function Get-FirstPropertyValue {
    param(
        [Parameter(Mandatory = $true)]
        [xml]$ProjectXml,
        [Parameter(Mandatory = $true)]
        [string]$PropertyName
    )

    $propertyGroups = $ProjectXml.SelectNodes("/*[local-name()='Project']/*[local-name()='PropertyGroup']")
    foreach ($propertyGroup in $propertyGroups) {
        $propertyNode = $propertyGroup.SelectSingleNode("*[local-name()='$PropertyName']")
        if ($null -ne $propertyNode -and -not [string]::IsNullOrWhiteSpace([string]$propertyNode.InnerText)) {
            return [string]$propertyNode.InnerText
        }
    }

    return $null
}

function Get-ProjectOrigin {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectPath
    )

    switch -Wildcard ($ProjectPath) {
        "src/Incursa.Platform.InMemory*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "src/Incursa.Platform.Postgres*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "src/Incursa.Platform.SqlServer*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "tests/Incursa.Platform.InMemory.Tests*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "tests/Incursa.Platform.Postgres.Tests*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "tests/Incursa.Platform.SqlServer.Tests*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "tools/migrations*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-public"
            }
        }
        "src/Incursa.Integrations.Cloudflare*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-cloudflare"
            }
        }
        "tests/Incursa.Integrations.Cloudflare*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-cloudflare"
            }
        }
        "src/Incursa.Integrations.WorkOS*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-workos"
            }
        }
        "tests/Incursa.Integrations.WorkOS*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-workos"
            }
        }
        "src/Incursa.Integrations.ElectronicNotary*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-electronicnotary"
            }
        }
        "tests/Incursa.Integrations.ElectronicNotary*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-electronicnotary"
            }
        }
        "src/Incursa.Platform.Email*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-postmark"
            }
        }
        "tests/Incursa.Platform.Email.Tests/*" {
            return [ordered]@{
                kind = "imported-repo"
                sourcePath = "C:/src/incursa/integrations-postmark"
            }
        }
        default {
            return [ordered]@{
                kind = "existing-repo"
                sourcePath = $ExistingRepoSourcePath
            }
        }
    }
}

function Get-ReleaseGroup {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectPath
    )

    switch -Wildcard ($ProjectPath) {
        "src/*" { return "platform" }
        "tests/Incursa.Platform.TestUtilities/*" { return "test-support" }
        "tools/observability/*" { return "observability-tools" }
        "tools/prose/*" { return "prose-tools" }
        "tools/testdocs/*" { return "testdocs-tools" }
        default { return $null }
    }
}

function Get-CatalogMetadata {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectPath,
        [Parameter(Mandatory = $true)]
        [string]$ProjectName
    )

    if ($ProjectPath -eq "scripts/testing/postgres-test/qualification/PostgresTestQualification.csproj") {
        return [ordered]@{
            zone = "scripts"
            category = "qualification"
            classification = "test-only"
            packable = $false
            publishable = $false
            notes = "Connected PostgreSQL qualification executable retained for evidence collection and excluded from packing and publication."
        }
    }

    if ($ProjectPath -like "tests/*") {
        if ($ProjectPath -eq "tests/Incursa.Platform.TestUtilities/Incursa.Platform.TestUtilities.csproj") {
            return [ordered]@{
                zone = "tests"
                category = "testing"
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = "Reusable test harness package consumed by downstream provider and integration test projects."
            }
        }

        if ($ProjectPath -match "/Incursa\.Platform\.Smoke\." -or $ProjectName -like "*Smoke*") {
            return [ordered]@{
                zone = "tests"
                category = "smoke"
                classification = "smoke/sample"
                packable = $false
                publishable = $false
                notes = "Smoke/sample coverage project preserved for hosted verification and demo flows."
            }
        }

        return [ordered]@{
            zone = "tests"
            category = "tests"
            classification = "test-only"
            packable = $false
            publishable = $false
            notes = "Automated test project."
        }
    }

    if ($ProjectName -eq "Incursa.Platform.SchemaMigrations.Cli") {
        return [ordered]@{
            zone = "tools"
            category = "tools"
            classification = "transfer-staged"
            packable = $false
            publishable = $false
            notes = "Schema migrator source transferred from integrations-public; packing and publication remain blocked pending epoch selection, PF-M3.1 qualification, and owner approval."
        }
    }

    if ($ProjectPath -like "tools/*") {
        return [ordered]@{
            zone = "tools"
            category = "tools"
            classification = "tool-only"
            packable = $true
            publishable = $true
            notes = "Tooling/analyzer package intentionally shipped from this repository."
        }
    }

    if ($ProjectPath -like "src/*") {
        if ($ProjectPath -eq "src/Incursa.Platform/Incursa.Platform.csproj") {
            return [ordered]@{
                zone = "src"
                category = "core"
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = "Core durable processing abstractions and orchestration."
            }
        }

        if ($ProjectName -in @("Incursa.Platform.SqlServer", "Incursa.Platform.Postgres", "Incursa.Platform.InMemory")) {
            return [ordered]@{
                zone = "src"
                category = "providers"
                classification = "transfer-staged"
                packable = $false
                publishable = $false
                notes = "Provider source transferred from integrations-public; packing and publication remain blocked pending epoch selection, PF-M3.1 qualification, and owner approval."
            }
        }

        if ($ProjectName -eq "Incursa.Integrations.Storage.Azure") {
            return [ordered]@{
                zone = "src"
                category = "integrations"
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = "Public Azure storage provider adapter for Incursa.Platform.Storage."
            }
        }

        if ($ProjectName -like "Incursa.Platform.Email*") {
            $category = switch -Regex ($ProjectName) {
                "\.AspNetCore$" { "hosting"; break }
                "\.Postmark$" { "integrations"; break }
                "\.(SqlServer|Postgres)$" { "providers"; break }
                default { "capabilities" }
            }

            $notes = switch -Regex ($ProjectName) {
                "\.AspNetCore$" { "Hosting adapter for the public email capability family imported from the Postmark/email integration repo."; break }
                "\.Postmark$" { "Postmark provider adapter imported from the Postmark/email integration repo and normalized into the public repository."; break }
                "\.(SqlServer|Postgres)$" { "Database provider adapter for the public email capability family imported from the Postmark/email integration repo."; break }
                default { "Provider-agnostic email capability package imported from the Postmark/email integration repo." }
            }

            return [ordered]@{
                zone = "src"
                category = $category
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = $notes
            }
        }

        if ($ProjectName -eq "Incursa.Integrations.WorkOS.Audit") {
            return [ordered]@{
                zone = "src"
                category = "integrations"
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = "Capability-specific WorkOS audit sink package retained in the public repository surface."
            }
        }

        if ($ProjectName -in @(
                "Incursa.Integrations.WorkOS",
                "Incursa.Integrations.WorkOS.Abstractions",
                "Incursa.Integrations.WorkOS.Access",
                "Incursa.Integrations.WorkOS.AspNetCore",
                "Incursa.Integrations.WorkOS.Webhooks",
                "Incursa.Integrations.Cloudflare",
                "Incursa.Integrations.Cloudflare.Dns",
                "Incursa.Integrations.Cloudflare.CustomDomains",
                "Incursa.Integrations.ElectronicNotary",
                "Incursa.Integrations.ElectronicNotary.Abstractions",
                "Incursa.Integrations.ElectronicNotary.Proof",
                "Incursa.Integrations.ElectronicNotary.Proof.AspNetCore",
                "Incursa.Integrations.Stripe")) {
            return [ordered]@{
                zone = "src"
                category = "integrations"
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = "Capability-specific provider adapter package."
            }
        }

        if ($ProjectName -eq "Incursa.Integrations.Cloudflare.KvProbe") {
            return [ordered]@{
                zone = "src"
                category = "tools"
                classification = "tool-only"
                packable = $false
                publishable = $false
                notes = "Provider-specific Cloudflare probe executable kept in the public source tree."
            }
        }

        if ($ProjectName -match "\.AspNetCore$" -or $ProjectName -match "\.Razor$" -or $ProjectName -eq "Incursa.Platform.Metrics.HttpServer") {
            return [ordered]@{
                zone = "src"
                category = "hosting"
                classification = "public-packable"
                packable = $true
                publishable = $true
                notes = "Hosting adapter or ASP.NET Core integration package."
            }
        }

        return [ordered]@{
            zone = "src"
            category = "capabilities"
            classification = "public-packable"
            packable = $true
            publishable = $true
            notes = "Public capability package."
        }
    }

    throw "Unclassified project path '$ProjectPath'."
}

$excludedDirectoryPattern = [regex]"[\\/](artifacts|bin|obj|node_modules|StrykerOutput|\.git)[\\/]"

$projectFiles = Get-ChildItem -Path $RepoRoot -Recurse -File -Filter "*.csproj" |
    Where-Object { $excludedDirectoryPattern.IsMatch($_.FullName) -eq $false } |
    Sort-Object FullName

$catalogEntries = foreach ($projectFile in $projectFiles) {
    $projectPath = Get-RelativePath -FullPath $projectFile.FullName
    [xml]$projectXml = Get-Content -LiteralPath $projectFile.FullName -Raw

    $projectName = $projectFile.BaseName
    $packageId = Get-FirstPropertyValue -ProjectXml $projectXml -PropertyName "PackageId"
    if ([string]::IsNullOrWhiteSpace($packageId)) {
        $assemblyName = Get-FirstPropertyValue -ProjectXml $projectXml -PropertyName "AssemblyName"
        $packageId = if ([string]::IsNullOrWhiteSpace($assemblyName)) { $projectName } else { $assemblyName }
    }

    $metadata = Get-CatalogMetadata -ProjectPath $projectPath -ProjectName $projectName
    $origin = Get-ProjectOrigin -ProjectPath $projectPath
    $releaseGroup = if ($metadata.publishable) { Get-ReleaseGroup -ProjectPath $projectPath } else { $null }

    if ($metadata.publishable -and [string]::IsNullOrWhiteSpace($releaseGroup)) {
        throw "Publishable project '$projectPath' does not have a release group."
    }

    [ordered]@{
        projectPath = $projectPath
        packageId = $packageId
        zone = $metadata.zone
        category = $metadata.category
        classification = $metadata.classification
        packable = [bool]$metadata.packable
        publishable = [bool]$metadata.publishable
        releaseGroup = $releaseGroup
        origin = $origin
        notes = $metadata.notes
    }
}

$catalog = [ordered]@{
    generatedAt = (Get-Date).ToString("o")
    generatedBy = "eng/Generate-PackageCatalog.ps1"
    projects = $catalogEntries
}

$catalogDirectory = Split-Path -Parent $OutputPath
if (-not (Test-Path -LiteralPath $catalogDirectory)) {
    New-Item -ItemType Directory -Path $catalogDirectory | Out-Null
}

$catalog | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $OutputPath
Write-Host "Wrote $OutputPath"
