<#
.SYNOPSIS
    Creates or replaces an admin account for the admin panel's sign-in (POST /api/v2/auth/token), in user-secrets.

.DESCRIPTION
    Asks for the password twice without showing it, makes a PBKDF2-HMAC-SHA256 hash of it with a random 16-byte salt
    and 600,000 iterations (the same format and work factor as Pbkdf2PasswordHasher), and stores the user name and
    the hash in the API's user-secrets:

        AdminAccounts:Accounts:<Index>:UserName
        AdminAccounts:Accounts:<Index>:PasswordHash

    The password itself is never stored, printed or passed on a command line. Restart the API afterwards.

    Outside Development, put the same two settings in the deployment's configuration (a key vault or environment
    variables such as AdminAccounts__Accounts__0__PasswordHash); -HashOnly prints the hash for that, and nothing else.

    Works in Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
    ./scripts/admin/Set-AdminAccount.ps1 -UserName back.office

.EXAMPLE
    ./scripts/admin/Set-AdminAccount.ps1 -UserName second.admin -Index 1
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z0-9._@-]{1,64}$')]
    [string] $UserName,

    # Which account to write: 0 for the first, 1 for a second one, and so on.
    [ValidateRange(0, 99)]
    [int] $Index = 0,

    # Print the hash instead of writing user-secrets, for a deployment's own configuration.
    [switch] $HashOnly,

    # For automation and tests only: the password as a SecureString instead of the two prompts.
    [System.Security.SecureString] $Password,

    # 12 characters at least; a pass phrase of several words is better than a short complex password.
    [ValidateRange(12, 256)]
    [int] $MinimumLength = 12
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
$iterations = 600000

function ConvertTo-Utf8Bytes([System.Security.SecureString] $secure) {
    $pointer = [System.Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    # The comma keeps the array whole: a function would otherwise return its bytes one by one, as object[].
    try { return ,[System.Text.Encoding]::UTF8.GetBytes([System.Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)) }
    finally { [System.Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
}

if ($Password) { $first = $Password; $second = $Password }
else {
    $first = Read-Host -AsSecureString "Password for $UserName (at least $MinimumLength characters)"
    $second = Read-Host -AsSecureString 'The same password again'
}
[byte[]] $passwordBytes = ConvertTo-Utf8Bytes $first
[byte[]] $againBytes = ConvertTo-Utf8Bytes $second
try {
    if ($passwordBytes.Length -lt $MinimumLength) { throw "The password is shorter than $MinimumLength characters. Nothing was changed." }
    if ([Convert]::ToBase64String($passwordBytes) -ne [Convert]::ToBase64String($againBytes)) { throw 'The two passwords differ. Nothing was changed.' }

    $salt = New-Object byte[] 16
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($salt) } finally { $random.Dispose() }
    # ::new with typed arguments, so the byte[] overload is the one called, never the string one.
    $kdf = [System.Security.Cryptography.Rfc2898DeriveBytes]::new([byte[]] $passwordBytes, [byte[]] $salt, [int] $iterations, [System.Security.Cryptography.HashAlgorithmName]::SHA256)
    try { $hash = $kdf.GetBytes(32) } finally { $kdf.Dispose() }
}
finally {
    [Array]::Clear($passwordBytes, 0, $passwordBytes.Length)
    [Array]::Clear($againBytes, 0, $againBytes.Length)
}

$stored = 'PBKDF2-SHA256$' + $iterations + '$' + [Convert]::ToBase64String($salt) + '$' + [Convert]::ToBase64String($hash)
if ($HashOnly) {
    Write-Output $stored
    return
}

$api = Join-Path $root 'src/ApexPost.Api'
dotnet user-secrets set "AdminAccounts:Accounts:${Index}:UserName" $UserName --project $api | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet user-secrets could not write the user name.' }
dotnet user-secrets set "AdminAccounts:Accounts:${Index}:PasswordHash" $stored --project $api | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet user-secrets could not write the password hash.' }
Write-Host "Admin account $Index ($UserName) is set. Restart the API to use it."
