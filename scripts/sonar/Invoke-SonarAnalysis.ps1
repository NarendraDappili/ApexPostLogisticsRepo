<#
.SYNOPSIS
    Runs a full SonarQube analysis of ApexPost.BackEnd.slnf (the solution without the MAUI app) with test results and coverlet coverage (OpenCover).

.DESCRIPTION
    1. dotnet-sonarscanner begin  (the local tool pinned in dotnet-tools.json)
    2. dotnet build of the whole solution, so the analyzers see every file. No -warnaserror here: the scanner reports
       its findings as build warnings. The zero-warning rule is checked by the normal build and by CI.
    3. dotnet test on every test project, with coverlet.runsettings (OpenCover) and TRX results. The integration
       tests need SQL Server, found as in Week 5 (tests/Shared/TestSqlServer.cs).
    4. dotnet-sonarscanner end, which uploads to the server.

    -Version sets sonar.projectVersion. The project's new code period is "previous version"
    (Initialize-SonarProject.ps1), so the first 6.0 analysis after the 5.0 baseline starts the Week 6 new code.

    Scope: vendored front-end libraries (wwwroot/lib), the NSwag-generated client, EF migrations and Reqnroll's
    generated code are not ApexPost's own code, so they are excluded (QUALITY-REPORT.md, Scope).

.EXAMPLE
    .\scripts\sonar\Invoke-SonarAnalysis.ps1 -Version 5.0      # the Week 6 baseline (the code as Week 5 left it)

.EXAMPLE
    .\scripts\sonar\Invoke-SonarAnalysis.ps1 -Version 6.0      # every Week 6 analysis after the baseline
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [string] $HostUrl = 'http://localhost:9000',
    [string] $ProjectKey = 'ApexPost_Project'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Set-Location $root
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')

$token = Get-SonarToken
$results = Join-Path $root 'TestResults\sonar'
if (Test-Path $results) { Remove-Item -Recurse -Force $results }

$exclusions = @(
    '**/wwwroot/lib/**'
    'src/ApexPost.Client/Generated/**'
    '**/Migrations/**'
    '**/*.feature.cs'
    'TestResults/**'
) -join ','

Invoke-Checked { dotnet tool restore } 'dotnet tool restore'

# While .sonarqube\conf\SonarQubeAnalysisConfig.xml exists, the scanner's MSBuild hook (installed in the user's
# ImportBefore folder by 'begin') adds the Sonar analyzers to EVERY command-line build started from this folder.
# The working folder is therefore always deleted at the end, even after a failure, so normal builds stay untouched.
$workFolder = Join-Path $root '.sonarqube'
try {

Write-Host "1/4 sonarscanner begin (version $Version)"
Invoke-Checked {
    dotnet tool run dotnet-sonarscanner begin `
        "/k:$ProjectKey" "/n:ApexPost" "/v:$Version" `
        "/d:sonar.host.url=$HostUrl" "/d:sonar.token=$token" `
        "/d:sonar.cs.opencover.reportsPaths=$results\**\coverage.opencover.xml" `
        "/d:sonar.cs.vstest.reportsPaths=$results\*.trx" `
        "/d:sonar.exclusions=$exclusions" `
        "/d:sonar.coverage.exclusions=**/Program.cs"
} 'sonarscanner begin'

Write-Host '2/4 build'
Invoke-Checked { dotnet build ApexPost.BackEnd.slnf --configuration Release --no-incremental } 'dotnet build'

Write-Host '3/4 tests with coverage'
# Every test project runs even if one fails, so the analysis still gets complete coverage. A failed test stops the
# script after the upload, because a red suite must not be reported as a baseline.
$testsFailed = $false
try {
    Invoke-Checked {
        dotnet test ApexPost.BackEnd.slnf --configuration Release --no-build --settings coverlet.runsettings `
            --collect 'XPlat Code Coverage' --logger trx --results-directory $results
    } 'dotnet test'
}
catch { $testsFailed = $true }

Write-Host '4/4 sonarscanner end (upload)'
Invoke-Checked { dotnet tool run dotnet-sonarscanner end "/d:sonar.token=$token" } 'sonarscanner end'

}
finally {
    # MSBuild's reused worker processes keep the scanner's task DLLs loaded; stop them so the folder can go.
    Invoke-Checked { dotnet build-server shutdown --msbuild } 'dotnet build-server shutdown'
    if (Test-Path $workFolder) {
        Remove-Item -Recurse -Force $workFolder -ErrorAction SilentlyContinue
        if (Test-Path (Join-Path $workFolder 'conf')) {
            Write-Warning "Could not delete $workFolder\conf: delete .sonarqube before the next normal build."
        }
    }
}

if ($testsFailed) { throw 'Some tests failed. The analysis was uploaded, but do not use it as evidence.' }
Write-Host "Done. Open $HostUrl/dashboard?id=$ProjectKey (the server needs a few seconds to process the report)."
