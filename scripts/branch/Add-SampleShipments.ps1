<#
.SYNOPSIS
    Adds fictional sample shipments, with their scans, to a Development API, so the Branch App has data to show.

.DESCRIPTION
    A fresh database has no tracked shipments: the Web app's demo seed fills the counter's tables, not the API's. This
    script fills the API's through its own endpoints, as the app and a courier would:

        POST /dev/token                          a token with the Admin and Courier roles (Development only)
        POST /api/v2/shipments                   each shipment, as an admin creates it
        POST /api/v2/shipments/{number}/scans    its scans, as a courier uploads them
        PATCH /api/v2/shipments/{number}/status  "out for delivery", which no scan sets

    It creates APX-24000001 to APX-24000034 by default, in turn Created, PickedUp, InTransit, OutForDelivery,
    Delivered and Failed: the same 34 shipments as the screenshots in docs/week7-8. The names, phone numbers and
    addresses are made up. A tracking number that already exists is skipped, so the script can be run again safely.
    Nothing is deleted.

    Start the API in Development first. POST /dev/token exists only there, so the script cannot touch any other
    environment. Tested in Windows PowerShell 5.1; it uses nothing that PowerShell 7 lacks.

.EXAMPLE
    ./scripts/branch/Add-SampleShipments.ps1

.EXAMPLE
    ./scripts/branch/Add-SampleShipments.ps1 -ApiBaseUrl http://localhost:5245/
#>
param(
    # The API's root: the https profile by default, or http://localhost:5245/ for the http profile.
    [ValidatePattern('^https?://[^/]+/$')]
    [string] $ApiBaseUrl = 'https://localhost:7245/',

    # How many shipments to add, from APX-24000001 on.
    [ValidateRange(1, 99)]
    [int] $Count = 34
)

$ErrorActionPreference = 'Stop'
$courierId = 'CR-1042'

function Invoke-Api([string] $Method, [string] $Path, $Body, [string] $Token) {
    $request = @{ Method = $Method; Uri = $ApiBaseUrl + $Path; ContentType = 'application/json'; UseBasicParsing = $true }
    if ($Token) { $request.Headers = @{ Authorization = "Bearer $Token" } }
    # Sent as UTF-8 bytes, so Windows PowerShell 5.1 does not change any character on the way.
    if ($null -ne $Body) { $request.Body = [System.Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 5 -Compress)) }
    Invoke-RestMethod @request
}

function Get-StatusCode($ErrorRecord) {
    $response = $ErrorRecord.Exception.Response
    if ($null -eq $response) { return 0 }
    return [int] $response.StatusCode
}

function New-Scan([string] $Type, [string] $Location, [double] $HoursAgo, [string] $Notes) {
    [ordered] @{
        scanId       = 'scan::' + [guid]::NewGuid().ToString()
        scanType     = $Type
        location     = $Location
        courierId    = $courierId
        scannedAtUtc = [DateTime]::UtcNow.AddHours(-$HoursAgo).ToString('o')
        notes        = $Notes
    }
}

# 1. A development token. A 404 here means the API is not running in Development.
try {
    $token = (Invoke-Api POST 'dev/token' ([ordered] @{ name = 'Sample data'; roles = @('Admin', 'Courier'); courierId = $courierId })).accessToken
}
catch {
    $code = Get-StatusCode $_
    if ($code -eq 404) { throw "POST /dev/token was not found at $ApiBaseUrl. Start the API in Development: dotnet run --project src/ApexPost.Api --launch-profile https" }
    if ($code -eq 0) { throw "The API at $ApiBaseUrl did not answer. Start it first: dotnet run --project src/ApexPost.Api --launch-profile https. ($($_.Exception.Message))" }
    throw
}

$people = @(
    @('Asha Verma', '12 Lake View Road', 'Hyderabad'),
    @('Daniel Brooks', '48 Station Street', 'Pune'),
    @('Meera Nair', '7 Temple Lane', 'Kochi'),
    @('Oliver Grant', '230 Harbour Road', 'Mumbai'),
    @('Farah Khan', '91 Garden Avenue', 'Bengaluru'),
    @('Rohan Desai', '16 Market Square', 'Hyderabad'),
    @('Lucia Romano', '5 Hill Crescent', 'Chennai')
)
$statuses = @('Created', 'PickedUp', 'InTransit', 'OutForDelivery', 'Delivered', 'Failed')
$added = 0; $skipped = 0

for ($i = 0; $i -lt $Count; $i++) {
    $number = 'APX-' + (24000001 + $i)
    $status = $statuses[$i % $statuses.Count]
    $person = $people[$i % $people.Count]
    $city = $person[2]

    # 2. Skip a shipment that is already there.
    try {
        $null = Invoke-Api GET "api/v2/shipments/$number" $null $token
        $skipped++
        continue
    }
    catch { if ((Get-StatusCode $_) -ne 404) { throw } }

    $null = Invoke-Api POST 'api/v2/shipments' ([ordered] @{
            trackingNumber   = $number
            recipientName    = $person[0]
            recipientPhone   = '+91 90000 ' + (10000 + $i)
            recipientAddress = $person[1]
            city             = $city
            weightKg         = [Math]::Round(0.4 + $i * 1.35, 2)
        }) $token

    # 3. Its scans, in the order a courier makes them. Each shipment's times differ by a few minutes.
    $offset = $i / 10.0
    $scans = @()
    if ($status -ne 'Created') { $scans += New-Scan 'Pickup' "ApexPost branch, $city" (50 + $offset) 'Collected at the counter' }
    if ($status -notin @('Created', 'PickedUp')) { $scans += New-Scan 'InTransit' 'Regional sorting centre' (26 + $offset) 'Arrived with the evening truck' }
    if ($scans.Count -gt 0) { $null = Invoke-Api POST "api/v2/shipments/$number/scans" @{ scans = $scans } $token }

    # 4. Out for delivery has no scan of its own; the last two statuses need it first.
    if ($status -in @('OutForDelivery', 'Delivered', 'Failed')) {
        $null = Invoke-Api PATCH "api/v2/shipments/$number/status" @{ status = 'OutForDelivery' } $token
    }
    if ($status -eq 'Delivered') { $null = Invoke-Api POST "api/v2/shipments/$number/scans" @{ scans = @(New-Scan 'Delivered' $city (3 + $offset) 'Handed to the recipient') } $token }
    if ($status -eq 'Failed') { $null = Invoke-Api POST "api/v2/shipments/$number/scans" @{ scans = @(New-Scan 'Failed' $city (3 + $offset) 'Nobody at the address') } $token }
    $added++
}

Write-Host "Added $added sample shipments, skipped $skipped that already existed."
foreach ($status in @('') + $statuses) {
    $query = if ($status) { "&status=$status" } else { '' }
    $total = (Invoke-Api GET "api/v2/shipments?pageSize=1$query" $null $token).totalCount
    Write-Host ('  {0,-15} {1}' -f $(if ($status) { $status } else { 'All' }), $total)
}
