<#
.SYNOPSIS
    Creates or updates the quality gate "Apex" and assigns it to ApexPost. Safe to run again.

.DESCRIPTION
    The gate (QUALITY-REPORT.md section 2):

      Condition                           Fails when    Why
      new_violations                      > 0           no new issue of any severity, so no new Blocker or Critical
      new_security_hotspots_reviewed      < 100 %       every new security hotspot is reviewed
      new_duplicated_lines_density        > 3 %         new code is not copy-pasted
      new_coverage                        < 80 %        new code is tested (the brief asks for at least 70 %)
      coverage                            < 90 %        the whole code base keeps its Week 5 level (92.1 % at 5.0)

    The four new-code conditions are what keeps quality from slipping: the code that changes is the code that must be
    clean. The overall coverage condition is the one exception, because Week 5 already reached 92 % and that must not
    erode. Conditions on the gate that are not in this list are removed, so the server always matches this script.

.EXAMPLE
    .\scripts\sonar\New-QualityGate.ps1
#>
param(
    [string] $HostUrl = 'http://localhost:9000',
    [string] $ProjectKey = 'ApexPost_Project',
    [string] $GateName = 'Apex',
    # Also make the gate the server default, for projects that are created later.
    [switch] $SetAsDefault
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')
$token = Get-SonarToken

$wanted = @(
    @{ metric = 'new_violations';                 op = 'GT'; error = '0' }
    @{ metric = 'new_security_hotspots_reviewed'; op = 'LT'; error = '100' }
    @{ metric = 'new_duplicated_lines_density';   op = 'GT'; error = '3' }
    @{ metric = 'new_coverage';                   op = 'LT'; error = '80' }
    @{ metric = 'coverage';                       op = 'LT'; error = '90' }
)

$gates = Invoke-SonarApi -Path 'api/qualitygates/list' -HostUrl $HostUrl -Token $token
if (-not (@($gates.qualitygates) | Where-Object { $_.name -eq $GateName })) {
    Invoke-SonarApi -Method POST -Path 'api/qualitygates/create' -Query @{ name = $GateName } -HostUrl $HostUrl -Token $token | Out-Null
    Write-Host "Gate '$GateName' created"
}

$current = @((Invoke-SonarApi -Path 'api/qualitygates/show' -Query @{ name = $GateName } -HostUrl $HostUrl -Token $token).conditions)

foreach ($condition in $wanted) {
    $existing = $current | Where-Object { $_.metric -eq $condition.metric } | Select-Object -First 1
    if (-not $existing) {
        Invoke-SonarApi -Method POST -Path 'api/qualitygates/create_condition' -HostUrl $HostUrl -Token $token `
            -Query @{ gateName = $GateName; metric = $condition.metric; op = $condition.op; error = $condition.error } | Out-Null
        Write-Host ("  added    {0} {1} {2}" -f $condition.metric, $condition.op, $condition.error)
    }
    elseif ($existing.op -ne $condition.op -or [string] $existing.error -ne $condition.error) {
        Invoke-SonarApi -Method POST -Path 'api/qualitygates/update_condition' -HostUrl $HostUrl -Token $token `
            -Query @{ id = $existing.id; metric = $condition.metric; op = $condition.op; error = $condition.error } | Out-Null
        Write-Host ("  updated  {0} {1} {2} (was {3} {4})" -f $condition.metric, $condition.op, $condition.error, $existing.op, $existing.error)
    }
    else {
        Write-Host ("  ok       {0} {1} {2}" -f $condition.metric, $condition.op, $condition.error)
    }
}

foreach ($extra in $current | Where-Object { $wantedMetric = $_.metric; -not ($wanted | Where-Object { $_.metric -eq $wantedMetric }) }) {
    Invoke-SonarApi -Method POST -Path 'api/qualitygates/delete_condition' -Query @{ id = $extra.id } -HostUrl $HostUrl -Token $token | Out-Null
    Write-Host ("  removed  {0} {1} {2} (not part of the gate definition)" -f $extra.metric, $extra.op, $extra.error)
}

Invoke-SonarApi -Method POST -Path 'api/qualitygates/select' -Query @{ gateName = $GateName; projectKey = $ProjectKey } -HostUrl $HostUrl -Token $token | Out-Null
Write-Host "Gate '$GateName' is assigned to '$ProjectKey'. It is evaluated at the next analysis."

if ($SetAsDefault) {
    Invoke-SonarApi -Method POST -Path 'api/qualitygates/set_as_default' -Query @{ name = $GateName } -HostUrl $HostUrl -Token $token | Out-Null
    Write-Host "Gate '$GateName' is now the server default"
}
