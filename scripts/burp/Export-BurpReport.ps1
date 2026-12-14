<#
.SYNOPSIS
    Turns the requests saved from Burp Suite into a redacted report in docs/week6/burp/<Name>/, so the results live in Git.

.DESCRIPTION
    Burp Suite Community has no report export (the HTML report is a Professional feature, for scanner issues). What it
    can do is save requests: in Proxy > HTTP history or Repeater, select the items, right-click, "Save items", and save
    the XML OUTSIDE the repository. That XML holds every request and response in full: bearer tokens, cookies, partner
    keys and passwords. It must never be committed.

    This script reads it and writes:
      items.json    every request and response, with every secret replaced by <redacted>, bodies cut to 2,000 characters
      summary.md    the readable version: one row per request with its test ID, status and security headers

    The test ID is the item's Burp comment (right-click an item in HTTP history, "Add comment", e.g. HDR-01) or, when it
    has none, the request's X-Test-Id header. With -Run, only requests whose X-Test-Run header has that value are kept
    (the scripted run labels each request "before" or "after" the fixes), so one saved file can give both reports.
    Before writing, the output is checked again for anything that looks like a token; if one is left, nothing is written.

.EXAMPLE
    .\scripts\burp\Export-BurpReport.ps1 -XmlPath "$env:USERPROFILE\Documents\burp\after-fixes.xml" -Name after-fixes
#>
param(
    [Parameter(Mandatory)] [string] $XmlPath,
    [Parameter(Mandatory)] [ValidatePattern('^[a-z0-9-]+$')] [string] $Name,
    [string] $Run,
    [int] $MaxBodyLength = 2000
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$xmlFull = (Resolve-Path $XmlPath).Path
if ($xmlFull.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Save the Burp XML outside the repository ($root): it holds tokens, cookies and keys."
}

$secretHeaders = 'Authorization', 'Cookie', 'Set-Cookie', 'X-Api-Key', 'Proxy-Authorization'

function Get-Text([System.Xml.XmlElement] $Element) {
    if ($null -eq $Element -or [string]::IsNullOrEmpty($Element.InnerText)) { return '' }
    if ($Element.GetAttribute('base64') -eq 'true') {
        $bytes = [Convert]::FromBase64String($Element.InnerText)
        # The API and the apps answer in UTF-8; a binary body (an image) only becomes unreadable text, never an error.
        return [Text.Encoding]::UTF8.GetString($bytes)
    }
    return $Element.InnerText
}

function Hide-Secrets([string] $Text) {
    if (-not $Text) { return $Text }
    # Any JWT, wherever it appears (header, body, query string).
    $Text = [regex]::Replace($Text, 'eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*\.[A-Za-z0-9_-]*', '<redacted-jwt>')
    # JSON fields and form fields that carry a secret.
    $Text = [regex]::Replace($Text, '("(?:password|accessToken|access_token|token|key|apiKey)"\s*:\s*)"[^"]*"', '$1"<redacted>"', 'IgnoreCase')
    # Form fields, also with a model prefix such as Input.Password.
    $Text = [regex]::Replace($Text, '((?:^|[?&])(?:[\w.]*password|access_token|token|__RequestVerificationToken)=)[^&\s]*', '$1<redacted>', 'IgnoreCase, Multiline')
    $Text = [regex]::Replace($Text, '(name="__RequestVerificationToken"[^>]*value=")[^"]*', '$1<redacted>', 'IgnoreCase')
    $Text = [regex]::Replace($Text, '(value=")[^"]*("[^>]*name="__RequestVerificationToken")', '$1<redacted>$2', 'IgnoreCase')
    # A password input that a page renders back with its value.
    $Text = [regex]::Replace($Text, '(<input[^>]*type="password"[^>]*value=")[^"]*', '$1<redacted>', 'IgnoreCase')
    # ASP.NET Core data-protection payloads (cookies, antiforgery, Blazor component state): all start with CfDJ8.
    $Text = [regex]::Replace($Text, 'CfDJ8[A-Za-z0-9_+/=\\-]+', '<redacted-protected>')
    return $Text
}

function Split-Message([string] $Raw) {
    $at = $Raw.IndexOf("`r`n`r`n")
    $gap = 4
    if ($at -lt 0) { $at = $Raw.IndexOf("`n`n"); $gap = 2 }
    if ($at -lt 0) { $head = $Raw; $body = '' } else { $head = $Raw.Substring(0, $at); $body = $Raw.Substring($at + $gap) }
    $lines = @($head -split "`r?`n")
    $headers = [ordered]@{}
    foreach ($line in $lines | Select-Object -Skip 1) {
        $colon = $line.IndexOf(':')
        if ($colon -le 0) { continue }
        $headerName = $line.Substring(0, $colon).Trim()
        $value = $line.Substring($colon + 1).Trim()
        if ($secretHeaders -contains $headerName) {
            # Keep the scheme or the cookie's name and flags: they are the evidence; the value is the secret.
            if ($headerName -eq 'Authorization') { $value = ($value -split ' ')[0] + ' <redacted>' }
            elseif ($headerName -eq 'Set-Cookie') { $value = [regex]::Replace($value, '^([^=]+)=[^;]*', '$1=<redacted>') }
            elseif ($headerName -eq 'Cookie') { $value = [regex]::Replace($value, '([^=;\s]+)=[^;]*', '$1=<redacted>') }
            else { $value = '<redacted>' }
        }
        $headerKey = $headerName
        $n = 2
        while ($headers.Contains($headerKey)) { $headerKey = "$headerName ($n)"; $n++ }
        $headers[$headerKey] = Hide-Secrets $value
    }
    $body = Hide-Secrets $body
    if ($body.Length -gt $MaxBodyLength) { $body = $body.Substring(0, $MaxBodyLength) + " ... (cut, $($body.Length) characters)" }
    [pscustomobject]@{ FirstLine = Hide-Secrets $lines[0]; Headers = $headers; Body = $body }
}

[xml] $doc = Get-Content -LiteralPath $xmlFull -Raw -Encoding UTF8
$items = @($doc.SelectNodes('/items/item'))
if ($items.Count -eq 0) { throw 'No <item> in the file. Save it from Burp with "Save items".' }

$out = foreach ($item in $items) {
    $request = Split-Message (Get-Text $item.SelectSingleNode('request'))
    $response = Split-Message (Get-Text $item.SelectSingleNode('response'))
    if ($Run -and $request.Headers['X-Test-Run'] -ne $Run) { continue }
    $test = "$($item.SelectSingleNode('comment').InnerText)".Trim()
    if (-not $test -and $request.Headers['X-Test-Id']) { $test = $request.Headers['X-Test-Id'] }
    [pscustomobject]@{
        test     = $test
        time     = "$($item.SelectSingleNode('time').InnerText)"
        method   = "$($item.SelectSingleNode('method').InnerText)"
        url      = Hide-Secrets "$($item.SelectSingleNode('url').InnerText)"
        status   = "$($item.SelectSingleNode('status').InnerText)"
        mimeType = "$($item.SelectSingleNode('mimetype').InnerText)"
        request  = $request
        response = $response
    }
}

$out = @($out)
if ($out.Count -eq 0) { throw "No request matches -Run $Run." }
$json = $out | ConvertTo-Json -Depth 6
$leak = [regex]::Match($json, 'eyJ[A-Za-z0-9_-]{10,}|CfDJ8[A-Za-z0-9_-]{10,}|type=\\"password\\"(?:(?!\\u003e).)*value=\\"[^\\<]')
if ($leak.Success) { throw 'A token-like value is still in the output after redaction; nothing was written.' }

function Get-Header($message, [string] $headerName) {
    foreach ($key in $message.Headers.Keys) { if ($key -eq $headerName) { return $message.Headers[$key] } }
    return '-'
}

$rows = foreach ($entry in $out) {
    $path = ([uri] $entry.url).PathAndQuery -replace '\|', '\|'
    $test = if ($entry.test) { $entry.test } else { '-' }
    $cells = @(
        $test, $entry.method, "``$path``", $entry.status,
        (Get-Header $entry.response 'Cache-Control'), (Get-Header $entry.response 'X-Content-Type-Options'),
        (Get-Header $entry.response 'X-Frame-Options'), (Get-Header $entry.response 'Server')
    ) | ForEach-Object { "$_" -replace '\|', '\|' }
    '| ' + ($cells -join ' | ') + ' |'
}

$target = Join-Path $root "docs\week6\burp\$Name"
New-Item -ItemType Directory -Force $target | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $target 'items.json'), $json, $utf8)

$summary = @(
    "# Burp Suite: $Name"
    ''
    "Exported $(Get-Date -Format 'yyyy-MM-dd') from $($out.Count) requests saved in Burp Suite Community ($($doc.DocumentElement.GetAttribute('burpVersion'))), against localhost only. Tokens, cookies, keys and passwords are replaced by ``<redacted>``. Every request and response is in [items.json](items.json); the test IDs are in [../README.md](../README.md)."
    ''
    '| Test | Method | Path | Status | Cache-Control | X-Content-Type-Options | X-Frame-Options | Server |'
    '|---|---|---|---|---|---|---|---|'
) + $rows
[IO.File]::WriteAllText((Join-Path $target 'summary.md'), ($summary -join "`r`n") + "`r`n", $utf8)

Write-Host "Wrote $($out.Count) items to docs\week6\burp\$Name (items.json, summary.md). Review both before committing."
