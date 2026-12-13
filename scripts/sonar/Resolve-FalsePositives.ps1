<#
.SYNOPSIS
    Marks the reviewed false positives in SonarQube, each with its written justification. Safe to run again.

.DESCRIPTION
    Every entry below was reviewed by hand (QUALITY-REPORT.md section 3). The justification is added to the issue as a
    comment, then the issue is resolved as "false positive". Keeping the list here means the reasons are reviewed in
    Git like code, and a fresh SonarQube server can be brought to the same state.

    An issue is found by rule and file, not by its server key, so the script works on any server. An issue that is
    already resolved is left as it is.

.EXAMPLE
    .\scripts\sonar\Resolve-FalsePositives.ps1
#>
param(
    [string] $HostUrl = 'http://localhost:9000',
    [string] $ProjectKey = 'ApexPost_Project'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'SonarCommon.ps1')
$token = Get-SonarToken

$reviewed = @(
    @{
        Rule   = 'csharpsquid:S6418'
        File   = 'src/ApexPost.Infrastructure/Persistence/ApexPostDesignTimeDbContextFactory.cs'
        Reason = 'False positive. WebUserSecretsId is the UserSecretsId of ApexPost.Web: the name of the folder that holds the developer''s local user-secrets file, the same GUID that is in ApexPost.Web.csproj. It is not a credential and grants nothing. The secret itself (the connection string) is in that user-secrets file, outside the repository.'
    }
    @{
        Rule   = 'csharpsquid:S6967'
        File   = 'src/ApexPost.Web/Controllers/CatalogueController.cs'
        Reason = 'False positive. The action is marked [InvalidModelResponse], so the global ValidationActionFilter (Order -1000, registered for every MVC action in Program.cs) answers an invalid model with 400 ValidationProblemDetails before the action runs. A ModelState check inside the action could never be reached. Tests: An_invalid_price_revision_is_a_400_validation_problem_not_a_server_error and An_invalid_stock_adjustment_is_a_400_validation_problem_and_changes_no_stock.'
    }
)

foreach ($entry in $reviewed) {
    $found = Invoke-SonarApi -Path 'api/issues/search' -HostUrl $HostUrl -Token $token -Query @{
        componentKeys = $ProjectKey
        rules         = $entry.Rule
        resolved      = 'false'
        ps            = '100'
    }
    $open = @($found.issues | Where-Object { $_.component -eq "${ProjectKey}:$($entry.File)" })
    if ($open.Count -eq 0) {
        Write-Host ("  nothing open  {0} in {1}" -f $entry.Rule, $entry.File)
        continue
    }

    foreach ($issue in $open) {
        Invoke-SonarApi -Method POST -Path 'api/issues/add_comment' -Query @{ issue = $issue.key; text = $entry.Reason } -HostUrl $HostUrl -Token $token | Out-Null
        Invoke-SonarApi -Method POST -Path 'api/issues/do_transition' -Query @{ issue = $issue.key; transition = 'falsepositive' } -HostUrl $HostUrl -Token $token | Out-Null
        Write-Host ("  false positive  {0} at {1}:{2}" -f $entry.Rule, $entry.File, $issue.line)
    }
}
