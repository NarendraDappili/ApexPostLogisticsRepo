<#
.SYNOPSIS
    One-time setup of the local SonarQube server for ApexPost. Safe to run again.

.DESCRIPTION
    1. Switches the server to Standard Experience, so issues are reported as bugs, vulnerabilities and code smells,
       with Blocker / Critical / Major / Minor / Info severities: the vocabulary of the Week 6 brief.
       (Multi-Quality Rule mode would report software qualities with High / Medium / Low impact instead.)
    2. Creates the project 'ApexPost_Project' if it does not exist.
    3. Sets its new code period to "previous version". The baseline is analysed as version 5.0 (the code Week 5
       left), and every Week 6 analysis as 6.0, so "new code" means exactly the Week 6 changes.

.EXAMPLE
    .\scripts\sonar\Initialize-SonarProject.ps1
#>
param(
    [string] $HostUrl = 'http://localhost:9000',
    [string] $ProjectKey = 'ApexPost_Project',
    [string] $ProjectName = 'ApexPost'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')
$token = Get-SonarToken

# An analysis token (global or project) can upload an analysis but cannot change settings, create projects, read the
# issues for the export or create the quality gate. Say so plainly instead of failing later with a bare 403.
$me = Invoke-SonarApi -Path 'api/users/current' -HostUrl $HostUrl -Token $token
if (@($me.permissions.global) -notcontains 'admin') {
    throw "The token in SONAR_TOKEN (user '$($me.login)') has no administer permission. It is probably an analysis token: generate a token of type 'User token' instead (scripts/sonar/README.md, step 3)."
}

# A new server starts in MQR mode. The mode can only be changed through the v2 API (api/settings/set refuses it).
$modeUri = "$($HostUrl.TrimEnd('/'))/api/v2/clean-code-policy/mode"
$modeHeaders = @{ Authorization = "Bearer $token" }
if ((Invoke-RestMethod -Uri $modeUri -Headers $modeHeaders).mode -ne 'STANDARD_EXPERIENCE') {
    Invoke-RestMethod -Uri $modeUri -Headers $modeHeaders -Method Patch -ContentType 'application/merge-patch+json' `
        -Body '{"mode":"STANDARD_EXPERIENCE"}' | Out-Null
    Write-Host '1/3 Switched to Standard Experience (bugs, vulnerabilities, code smells). Analyses after this use it.'
}
else {
    Write-Host '1/3 Standard Experience is already on (bugs, vulnerabilities, code smells)'
}

$found = Invoke-SonarApi -Path 'api/projects/search' -Query @{ projects = $ProjectKey } -HostUrl $HostUrl -Token $token
if ($found.paging.total -eq 0) {
    Invoke-SonarApi -Method POST -Path 'api/projects/create' -Query @{ project = $ProjectKey; name = $ProjectName } -HostUrl $HostUrl -Token $token | Out-Null
    Write-Host "2/3 Project '$ProjectKey' created"
}
else {
    Write-Host "2/3 Project '$ProjectKey' already exists"
}

Invoke-SonarApi -Method POST -Path 'api/new_code_periods/set' -Query @{ project = $ProjectKey; type = 'PREVIOUS_VERSION' } -HostUrl $HostUrl -Token $token | Out-Null
Write-Host '3/3 New code period: previous version'
