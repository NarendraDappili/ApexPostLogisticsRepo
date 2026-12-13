<#
.SYNOPSIS
    Shared helpers for the scripts in scripts/sonar. Dot-source it: . "$PSScriptRoot\SonarCommon.ps1"

.DESCRIPTION
    The token is read from the SONAR_TOKEN environment variable: first the current process, then the user's saved
    variables (so a value set with [Environment]::SetEnvironmentVariable(..., 'User') works without reopening the
    terminal). It is never written to a file, printed or put in the repository.
#>

$script:SonarDefaults = @{
    HostUrl    = 'http://localhost:9000'
    ProjectKey = 'ApexPost_Project'
    Name       = 'ApexPost'
}

function Get-SonarToken {
    $token = $env:SONAR_TOKEN
    if ([string]::IsNullOrWhiteSpace($token)) { $token = [Environment]::GetEnvironmentVariable('SONAR_TOKEN', 'User') }
    if ([string]::IsNullOrWhiteSpace($token)) {
        throw 'SONAR_TOKEN is not set. Create a token in SonarQube (My Account > Security) and see scripts/sonar/README.md.'
    }
    $token
}

function Invoke-SonarApi {
    param(
        [Parameter(Mandatory)] [string] $Path,
        [hashtable] $Query = @{},
        [ValidateSet('GET', 'POST')] [string] $Method = 'GET',
        [string] $HostUrl = $script:SonarDefaults.HostUrl,
        [string] $Token = (Get-SonarToken)
    )
    $pairs = foreach ($key in $Query.Keys) { '{0}={1}' -f $key, [Uri]::EscapeDataString([string] $Query[$key]) }
    $uri = '{0}/{1}' -f $HostUrl.TrimEnd('/'), $Path.TrimStart('/')
    $headers = @{ Authorization = "Bearer $Token" }
    try {
        if ($Method -eq 'GET') {
            if ($pairs) { $uri = $uri + '?' + ($pairs -join '&') }
            return Invoke-RestMethod -Uri $uri -Headers $headers -Method Get
        }
        Invoke-RestMethod -Uri $uri -Headers $headers -Method Post -ContentType 'application/x-www-form-urlencoded' -Body ($pairs -join '&')
    }
    catch [System.Net.WebException] {
        # Windows PowerShell 5.1 hides the server's explanation; SonarQube puts it in the body as {"errors":[{"msg":...}]}.
        $detail = ''
        if ($_.Exception.Response) {
            $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
            try { $detail = $reader.ReadToEnd() } finally { $reader.Dispose() }
        }
        throw "SonarQube $Method $Path failed: $($_.Exception.Message) $detail"
    }
}

# Runs a native command and judges it by its exit code only. Windows PowerShell 5.1 turns anything a native program
# writes to stderr (docker's progress lines, for example) into an error record, which 'Stop' would make fatal.
function Invoke-Checked([scriptblock] $Command, [string] $What) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command 2>&1 | ForEach-Object { "$_" } } finally { $ErrorActionPreference = $previous }
    if ($LASTEXITCODE -ne 0) { throw "Stopped: $What failed with exit code $LASTEXITCODE." }
}
