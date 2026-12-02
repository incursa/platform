[CmdletBinding()]
param(
    [string]$CatalogPath = (Join-Path $PSScriptRoot "package-catalog.json")
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = "Stop"

$qualificationProjectPath = "scripts/testing/postgres-test/qualification/PostgresTestQualification.csproj"
$catalog = Get-Content -LiteralPath $CatalogPath -Raw | ConvertFrom-Json
$qualificationProjects = @($catalog.projects | Where-Object { $_.projectPath -eq $qualificationProjectPath })

if ($qualificationProjects.Count -ne 1) {
    throw "Expected exactly one package-catalog entry for '$qualificationProjectPath'; found $($qualificationProjects.Count)."
}

$qualificationProject = $qualificationProjects[0]
$expectedValues = [ordered]@{
    zone = "scripts"
    category = "qualification"
    classification = "test-only"
    packable = $false
    publishable = $false
}

$violations = @()
foreach ($propertyName in $expectedValues.Keys) {
    $actualValue = $qualificationProject.$propertyName
    $expectedValue = $expectedValues[$propertyName]
    if ($actualValue -ne $expectedValue) {
        $violations += "$propertyName must be '$expectedValue'; found '$actualValue'."
    }
}

if ($violations.Count -gt 0) {
    throw "PostgreSQL qualification package-catalog classification is invalid: $($violations -join ' ')"
}

Write-Host "Validated non-packable package-catalog classification for '$qualificationProjectPath'."
