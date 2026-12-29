# Creates .env with random development secrets for THIS machine (Windows / PowerShell 7+).
# Also stores them as .NET user secrets when the .NET SDK is installed.
#
#   pwsh scripts/setup-dev.ps1            # create .env if it does not exist
#   pwsh scripts/setup-dev.ps1 -Force     # replace an existing .env (new passwords!)
param([switch]$Force)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

$chars = [char[]]'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789'
function New-Random([int]$length) {
    -join (1..$length | ForEach-Object { $chars[[System.Security.Cryptography.RandomNumberGenerator]::GetInt32($chars.Length)] })
}
$keys = 'POSTGRES_PASSWORD', 'NOTIFICATIONS_TOKEN_SIGNING_KEY', 'STAFF_ADMIN_PASSWORD', 'STAFF_EDITOR_PASSWORD'

if ((Test-Path .env) -and -not $Force) {
    Write-Host '.env already exists - keeping its values (use -Force for new secrets).'
    $values = @{}
    foreach ($line in Get-Content .env) {
        foreach ($key in $keys) {
            if ($line -match "^$key=(.*)$") { $values[$key] = $Matches[1] }
        }
    }
    if (($keys | Where-Object { -not $values[$_] }).Count -gt 0) {
        Write-Error 'Some secrets in .env are empty (older setup?). Run: pwsh scripts/setup-dev.ps1 -Force'
    }
}
else {
    $values = @{
        POSTGRES_PASSWORD               = New-Random 32
        NOTIFICATIONS_TOKEN_SIGNING_KEY = New-Random 64
        STAFF_ADMIN_PASSWORD            = (New-Random 20) + 'aZ7'
        STAFF_EDITOR_PASSWORD           = (New-Random 20) + 'aZ7'
    }
    $lines = Get-Content .env.example | ForEach-Object {
        $line = $_
        foreach ($key in $keys) {
            if ($line -match "^$key=") { $line = "$key=$($values[$key])" }
        }
        $line
    }
    [System.IO.File]::WriteAllText((Join-Path (Get-Location) '.env'), ($lines -join "`n") + "`n")
    Write-Host 'Created .env'
}

if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $cs = "Host=localhost;Port=5432;Database=offero;Username=offero;Password=$($values.POSTGRES_PASSWORD)"
    foreach ($project in 'backend/src/Offero.Api', 'backend/src/Offero.Worker') {
        dotnet user-secrets set 'ConnectionStrings:Postgres' $cs --project $project | Out-Null
        dotnet user-secrets set 'Notifications:TokenSigningKey' $values.NOTIFICATIONS_TOKEN_SIGNING_KEY --project $project | Out-Null
    }
    dotnet user-secrets set 'StaffSeed:Users:0:Password' $values.STAFF_ADMIN_PASSWORD --project backend/src/Offero.Api | Out-Null
    dotnet user-secrets set 'StaffSeed:Users:1:Password' $values.STAFF_EDITOR_PASSWORD --project backend/src/Offero.Api | Out-Null
    Write-Host 'Stored the same values as .NET user secrets (for dotnet run).'
}

Write-Host ''
Write-Host 'Development sign-in (http://localhost:5173/login):'
Write-Host "  Admin   admin@offero.local   $($values.STAFF_ADMIN_PASSWORD)"
Write-Host "  Editor  editor@offero.local  $($values.STAFF_EDITOR_PASSWORD)"
Write-Host "They are stored in .env. If a database volume from an older setup exists, run 'docker compose down -v' once."
