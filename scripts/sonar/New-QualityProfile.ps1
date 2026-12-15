<#
.SYNOPSIS
    Creates or updates the C# quality profile "ApexPost way" and assigns it to ApexPost. Safe to run again.

.DESCRIPTION
    "ApexPost way" is the built-in "Sonar way core" profile plus one rule:

      csharpsquid:S3776  Cognitive Complexity of methods should not be too high  (threshold 15, the SonarSource default)

    SonarQube 26.x splits Sonar way into core, extended and comprehensive, and the default "core" profile does not
    contain S3776. Without this profile the analysis never measures complexity per method, so the brief's
    "refactor a method with high cognitive complexity below the threshold" could not be shown.

    Built-in profiles cannot be edited, which is why this is a copy. The copy does not follow later changes to
    "Sonar way core"; running this script again does not re-copy it either. Delete the profile in the UI and run
    the script to start from a fresh copy. The profile takes effect at the next analysis.

.EXAMPLE
    .\scripts\sonar\New-QualityProfile.ps1
#>
param(
    [string] $HostUrl = 'http://localhost:9000',
    [string] $ProjectKey = 'ApexPost_Project',
    [string] $ProfileName = 'ApexPost way',
    [string] $ParentName = 'Sonar way core',
    [int] $CognitiveComplexityThreshold = 15
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')
$token = Get-SonarToken

$profiles = @((Invoke-SonarApi -Path 'api/qualityprofiles/search' -Query @{ language = 'cs' } -HostUrl $HostUrl -Token $token).profiles)
$profile = $profiles | Where-Object { $_.name -eq $ProfileName } | Select-Object -First 1
if (-not $profile) {
    $parent = $profiles | Where-Object { $_.name -eq $ParentName } | Select-Object -First 1
    if (-not $parent) { throw "The C# profile '$ParentName' does not exist on this server." }
    $profile = Invoke-SonarApi -Method POST -Path 'api/qualityprofiles/copy' -Query @{ fromKey = $parent.key; toName = $ProfileName } -HostUrl $HostUrl -Token $token
    Write-Host "Profile '$ProfileName' created as a copy of '$ParentName'"
}
else {
    Write-Host "Profile '$ProfileName' already exists"
}

Invoke-SonarApi -Method POST -Path 'api/qualityprofiles/activate_rule' -HostUrl $HostUrl -Token $token -Query @{
    key    = $profile.key
    rule   = 'csharpsquid:S3776'
    params = "threshold=$CognitiveComplexityThreshold;propertyThreshold=3"
} | Out-Null
Write-Host "  S3776 cognitive complexity: active, threshold $CognitiveComplexityThreshold"

Invoke-SonarApi -Method POST -Path 'api/qualityprofiles/add_project' -HostUrl $HostUrl -Token $token `
    -Query @{ language = 'cs'; project = $ProjectKey; qualityProfile = $ProfileName } | Out-Null
Write-Host "Profile '$ProfileName' is assigned to '$ProjectKey' for C#. It is used from the next analysis."
