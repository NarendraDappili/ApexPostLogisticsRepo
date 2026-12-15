<#
.SYNOPSIS
    Starts the local SonarQube Community container and waits until it is ready.

.DESCRIPTION
    Uses tools/sonarqube/docker-compose.yml. SonarQube takes one to three minutes to start the first time. The script
    polls api/system/status (no token needed) until it answers UP.

.EXAMPLE
    .\scripts\sonar\Start-SonarQube.ps1
#>
param(
    [string] $HostUrl = 'http://localhost:9000',
    [int] $TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')

Invoke-Checked { docker compose -f (Join-Path $root 'tools\sonarqube\docker-compose.yml') up -d } 'docker compose up'

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$status = 'STARTING'
while ((Get-Date) -lt $deadline) {
    try { $status = (Invoke-RestMethod -Uri "$HostUrl/api/system/status" -TimeoutSec 5).status } catch { $status = 'STARTING' }
    if ($status -eq 'UP') { break }
    Write-Host "SonarQube is $status, waiting..."
    Start-Sleep -Seconds 5
}
if ($status -ne 'UP') { throw "SonarQube did not report UP within $TimeoutSeconds seconds (last status: $status)." }
Write-Host "SonarQube is UP at $HostUrl"
