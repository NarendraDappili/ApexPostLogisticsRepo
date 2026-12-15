<#
.SYNOPSIS
    Exports the latest SonarQube analysis of ApexPost into docs/week6/sonar/<Name>/ so the results live in Git.

.DESCRIPTION
    SonarQube Community has no report export, so this reads the Web API and writes:
      gate.json       the quality gate, its status and every condition
      measures.json   every project measure (overall and new code)
      issues.json     every open issue: rule, type, severity, file, line, message, effort
      hotspots.json   every security hotspot, with its review status
      summary.md      the readable version: the numbers QUALITY-REPORT.md quotes

    It first waits until the server has finished processing the last upload (the Compute Engine queue is empty).

.EXAMPLE
    .\scripts\sonar\Export-SonarReport.ps1 -Name baseline

.EXAMPLE
    .\scripts\sonar\Export-SonarReport.ps1 -Name after-fixes
#>
param(
    [Parameter(Mandatory)] [ValidatePattern('^[a-z0-9-]+$')] [string] $Name,
    [string] $HostUrl = 'http://localhost:9000',
    [string] $ProjectKey = 'ApexPost_Project'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')
$token = Get-SonarToken
function Get-Sonar([string] $Path, [hashtable] $Query = @{}) { Invoke-SonarApi -Path $Path -Query $Query -HostUrl $HostUrl -Token $token }

# --- wait for the Compute Engine -------------------------------------------------------------------------------------
$deadline = (Get-Date).AddMinutes(10)
do {
    $ce = Get-Sonar 'api/ce/component' @{ component = $ProjectKey }
    if (@($ce.queue).Count -eq 0) { break }
    Write-Host 'Waiting for SonarQube to finish processing the analysis...'
    Start-Sleep -Seconds 5
} while ((Get-Date) -lt $deadline)
if ($ce.current.status -ne 'SUCCESS') { throw "The last analysis task did not succeed (status: $($ce.current.status))." }

$outDir = Join-Path $root "docs\week6\sonar\$Name"
New-Item -ItemType Directory -Force $outDir | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding $false
function Save-Text([string] $File, [string] $Text) { [IO.File]::WriteAllText((Join-Path $outDir $File), $Text, $utf8) }
function Save-Json([string] $File, $Value) { Save-Text $File (($Value | ConvertTo-Json -Depth 12) + "`n") }
function Get-RelativePath([string] $Component) { $Component -replace "^$([regex]::Escape($ProjectKey)):", '' }

# --- collect --------------------------------------------------------------------------------------------------------
$analysis = (Get-Sonar 'api/project_analyses/search' @{ project = $ProjectKey; ps = 1 }).analyses | Select-Object -First 1
$gateName = (Get-Sonar 'api/qualitygates/get_by_project' @{ project = $ProjectKey }).qualityGate.name
$gate = (Get-Sonar 'api/qualitygates/project_status' @{ projectKey = $ProjectKey }).projectStatus

$knownMetrics = (Get-Sonar 'api/metrics/search' @{ ps = 500 }).metrics
$wanted = @(
    'alert_status', 'bugs', 'reliability_rating', 'vulnerabilities', 'security_rating', 'security_hotspots',
    'security_hotspots_reviewed', 'security_review_rating', 'code_smells', 'sqale_rating', 'sqale_index',
    'sqale_debt_ratio', 'coverage', 'line_coverage', 'branch_coverage', 'lines_to_cover', 'uncovered_lines',
    'conditions_to_cover', 'uncovered_conditions', 'duplicated_lines_density', 'duplicated_lines', 'duplicated_blocks',
    'duplicated_files', 'ncloc', 'lines', 'files', 'classes', 'functions', 'complexity', 'cognitive_complexity',
    'tests', 'test_failures', 'test_errors', 'skipped_tests', 'test_success_density',
    'new_bugs', 'new_vulnerabilities', 'new_code_smells', 'new_security_hotspots', 'new_security_hotspots_reviewed',
    'new_coverage', 'new_lines_to_cover', 'new_duplicated_lines_density', 'new_technical_debt', 'new_sqale_debt_ratio',
    'new_lines', 'new_violations', 'violations', 'blocker_violations', 'critical_violations', 'major_violations',
    'minor_violations', 'info_violations'
) | Where-Object { $knownMetrics.key -contains $_ }
$measureResponse = Get-Sonar 'api/measures/component' @{ component = $ProjectKey; metricKeys = ($wanted -join ',') }
$measures = [ordered]@{}
foreach ($m in $measureResponse.component.measures) {
    $value = $m.value
    if ($null -eq $value -and $m.period) { $value = $m.period.value }
    if ($null -eq $value -and $m.periods) { $value = $m.periods[0].value }
    $measures[$m.metric] = $value
}

$issues = New-Object System.Collections.Generic.List[object]
$ruleNames = @{}
$page = 1
do {
    $response = Get-Sonar 'api/issues/search' @{
        components = $ProjectKey; resolved = 'false'; ps = 500; p = $page; additionalFields = 'rules'; s = 'FILE_LINE'
    }
    foreach ($rule in $response.rules) { $ruleNames[$rule.key] = $rule.name }
    foreach ($i in $response.issues) {
        $issues.Add([pscustomobject][ordered]@{
                key      = $i.key
                rule     = $i.rule
                type     = $i.type
                severity = $i.severity
                file     = Get-RelativePath $i.component
                line     = $i.line
                message  = $i.message
                effort   = $i.effort
                tags     = $i.tags
            })
    }
    $page++
} while ($issues.Count -lt $response.paging.total -and $issues.Count -lt 10000)

$hotspots = New-Object System.Collections.Generic.List[object]
$page = 1
do {
    $response = Get-Sonar 'api/hotspots/search' @{ project = $ProjectKey; ps = 500; p = $page }
    foreach ($h in $response.hotspots) {
        $hotspots.Add([pscustomobject][ordered]@{
                key                      = $h.key
                rule                     = $h.ruleKey
                securityCategory         = $h.securityCategory
                vulnerabilityProbability = $h.vulnerabilityProbability
                status                   = $h.status
                resolution               = $h.resolution
                file                     = Get-RelativePath $h.component
                line                     = $h.line
                message                  = $h.message
            })
    }
    $page++
} while ($hotspots.Count -lt $response.paging.total)

# --- save the raw data ----------------------------------------------------------------------------------------------
Save-Json 'gate.json' ([ordered]@{ gate = $gateName; analysis = $analysis; status = $gate })
Save-Json 'measures.json' $measures
Save-Json 'issues.json' ([ordered]@{ total = $issues.Count; rules = $ruleNames; issues = $issues })
Save-Json 'hotspots.json' ([ordered]@{ total = $hotspots.Count; hotspots = $hotspots })

# --- summary.md -----------------------------------------------------------------------------------------------------
function Get-Rating($value) { if ($null -eq $value) { return 'n/a' } 'ABCDE'[[int][double]::Parse($value, [Globalization.CultureInfo]::InvariantCulture) - 1] }
function Get-Debt($minutes) {
    if ($null -eq $minutes) { return 'n/a' }
    $total = [int]$minutes; $days = [math]::Floor($total / 480); $hours = [math]::Floor(($total % 480) / 60); $min = $total % 60
    $parts = @(); if ($days) { $parts += "${days}d" }; if ($hours) { $parts += "${hours}h" }; if ($min -or -not $parts) { $parts += "${min}min" }
    ($parts -join ' ') + " ($total min)"
}
function Get-Value([string] $Key, [string] $Suffix = '') { if ($measures.Contains($Key) -and $null -ne $measures[$Key]) { "$($measures[$Key])$Suffix" } else { 'n/a' } }
function Format-Cell([string] $Text) { ($Text -replace '\|', '\|' -replace '\r?\n', ' ') }

$severities = 'BLOCKER', 'CRITICAL', 'MAJOR', 'MINOR', 'INFO'
$types = 'BUG', 'VULNERABILITY', 'CODE_SMELL'
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("# SonarQube results: $Name")
$lines.Add('')
$lines.Add('Exported from the local SonarQube server by `scripts/sonar/Export-SonarReport.ps1`. Do not edit by hand.')
$lines.Add('')
$lines.Add('| | |')
$lines.Add('|---|---|')
$lines.Add("| Server | SonarQube $(Invoke-RestMethod "$HostUrl/api/server/version") (Community Build) |")
$lines.Add("| Analysis | $($analysis.date), project version $($analysis.projectVersion) |")
$lines.Add("| Quality gate | **$($gate.status)** ($gateName) |")
$lines.Add('')
$lines.Add('## Overall code')
$lines.Add('')
$lines.Add('| Measure | Value |')
$lines.Add('|---|---|')
$lines.Add("| Bugs | $(Get-Value bugs) (reliability $(Get-Rating $measures['reliability_rating'])) |")
$lines.Add("| Vulnerabilities | $(Get-Value vulnerabilities) (security $(Get-Rating $measures['security_rating'])) |")
$lines.Add("| Security hotspots | $(Get-Value security_hotspots), reviewed $(Get-Value security_hotspots_reviewed ' %') (review $(Get-Rating $measures['security_review_rating'])) |")
$lines.Add("| Code smells | $(Get-Value code_smells) (maintainability $(Get-Rating $measures['sqale_rating'])) |")
$lines.Add("| Technical debt | $(Get-Debt $measures['sqale_index']) |")
$lines.Add("| Debt ratio | $(Get-Value sqale_debt_ratio ' %') |")
$lines.Add("| Coverage | $(Get-Value coverage ' %') (lines $(Get-Value line_coverage ' %'), branches $(Get-Value branch_coverage ' %')) |")
$lines.Add("| Lines to cover / uncovered | $(Get-Value lines_to_cover) / $(Get-Value uncovered_lines) |")
$lines.Add("| Duplications | $(Get-Value duplicated_lines_density ' %') ($(Get-Value duplicated_lines) lines, $(Get-Value duplicated_blocks) blocks) |")
$lines.Add("| Size | $(Get-Value ncloc) lines of code, $(Get-Value files) files, $(Get-Value functions) functions |")
$lines.Add("| Complexity | cyclomatic $(Get-Value complexity), cognitive $(Get-Value cognitive_complexity) |")
$lines.Add("| Tests | $(Get-Value tests) run, $(Get-Value test_failures) failed, $(Get-Value test_errors) errors, $(Get-Value skipped_tests) skipped |")
$lines.Add('')
$lines.Add('## New code (since the previous version)')
$lines.Add('')
$lines.Add('| Measure | Value |')
$lines.Add('|---|---|')
foreach ($pair in @(
        @('New lines', 'new_lines', ''), @('New bugs', 'new_bugs', ''), @('New vulnerabilities', 'new_vulnerabilities', ''),
        @('New code smells', 'new_code_smells', ''), @('New security hotspots', 'new_security_hotspots', ''),
        @('New hotspots reviewed', 'new_security_hotspots_reviewed', ' %'), @('New code coverage', 'new_coverage', ' %'),
        @('New duplications', 'new_duplicated_lines_density', ' %'), @('New debt ratio', 'new_sqale_debt_ratio', ' %'))) {
    $lines.Add("| $($pair[0]) | $(Get-Value $pair[1] $pair[2]) |")
}
$lines.Add('')
$lines.Add('## Quality gate conditions')
$lines.Add('')
$lines.Add('| Metric | Condition | Actual | Status |')
$lines.Add('|---|---|---|---|')
foreach ($c in $gate.conditions) {
    $comparator = if ($c.comparator -eq 'LT') { 'is less than' } else { 'is greater than' }
    $lines.Add("| $($c.metricKey) | fails if it $comparator $($c.errorThreshold) | $($c.actualValue) | $($c.status) |")
}
$lines.Add('')
$lines.Add("## Open issues by type and severity ($($issues.Count) in total)")
$lines.Add('')
$lines.Add('| Type | ' + ($severities -join ' | ') + ' | Total |')
$lines.Add('|---|' + ('---|' * ($severities.Count + 1)))
foreach ($t in $types) {
    $ofType = @($issues | Where-Object type -eq $t)
    $cells = foreach ($s in $severities) { @($ofType | Where-Object severity -eq $s).Count }
    $lines.Add("| $t | " + ($cells -join ' | ') + " | $($ofType.Count) |")
}
$lines.Add('')
$lines.Add('## Most frequent rules')
$lines.Add('')
$lines.Add('| Rule | Name | Type | Count |')
$lines.Add('|---|---|---|---|')
foreach ($g in ($issues | Group-Object rule | Sort-Object Count -Descending | Select-Object -First 20)) {
    $lines.Add("| $($g.Name) | $(Format-Cell $ruleNames[$g.Name]) | $($g.Group[0].type) | $($g.Count) |")
}
$lines.Add('')
$lines.Add('## Every Blocker and Critical issue')
$lines.Add('')
$serious = @($issues | Where-Object { $_.severity -in 'BLOCKER', 'CRITICAL' })
if ($serious.Count -eq 0) { $lines.Add('None.') }
else {
    $lines.Add('| Severity | Type | Rule | File:line | Message |')
    $lines.Add('|---|---|---|---|---|')
    foreach ($i in $serious) { $lines.Add("| $($i.severity) | $($i.type) | $($i.rule) | $($i.file):$($i.line) | $(Format-Cell $i.message) |") }
}
$lines.Add('')
$lines.Add('## Cognitive complexity over the threshold (csharpsquid:S3776)')
$lines.Add('')
$complex = @($issues | Where-Object rule -eq 'csharpsquid:S3776')
if ($complex.Count -eq 0) { $lines.Add('None.') }
else {
    $lines.Add('| File:line | Message |')
    $lines.Add('|---|---|')
    foreach ($i in $complex) { $lines.Add("| $($i.file):$($i.line) | $(Format-Cell $i.message) |") }
}
$lines.Add('')
$lines.Add("## Security hotspots ($($hotspots.Count))")
$lines.Add('')
if ($hotspots.Count -eq 0) { $lines.Add('None.') }
else {
    $lines.Add('| Probability | Category | Rule | File:line | Status | Message |')
    $lines.Add('|---|---|---|---|---|---|')
    foreach ($h in ($hotspots | Sort-Object vulnerabilityProbability, securityCategory)) {
        $status = if ($h.resolution) { "$($h.status) ($($h.resolution))" } else { $h.status }
        $lines.Add("| $($h.vulnerabilityProbability) | $($h.securityCategory) | $($h.rule) | $($h.file):$($h.line) | $status | $(Format-Cell $h.message) |")
    }
}
Save-Text 'summary.md' (($lines -join "`n") + "`n")

Write-Host "Exported $($issues.Count) issues and $($hotspots.Count) hotspots to docs/week6/sonar/$Name (gate: $($gate.status))"
