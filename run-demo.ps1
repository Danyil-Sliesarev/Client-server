# Generates local demo secrets and launches ASP.NET Core.
param([ValidateRange(1024,65535)][int]$Port = 5090)

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
function New-RandomSecret {
    $buffer = New-Object byte[] 48
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($buffer) } finally { $rng.Dispose() }
    [Convert]::ToBase64String($buffer)
}
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Auth__SigningKey = New-RandomSecret
$env:Demo__Enabled = 'true'
$env:ConnectionStrings__Booking = 'Data Source=runtime/demo.db'
$env:Storage__Path = 'runtime/demo-photos'
$env:Storage__AzureContainer = ''
$env:Bootstrap__AdminEmail = 'admin@booking.demo'
$env:Bootstrap__ManagerEmail = 'manager@booking.demo'

$secretPath = Join-Path $PSScriptRoot 'runtime/demo-accounts.json'
New-Item -ItemType Directory -Path (Split-Path $secretPath) -Force | Out-Null
if (Test-Path -LiteralPath $secretPath) {
    $passwords = Get-Content -LiteralPath $secretPath -Raw | ConvertFrom-Json
} else {
    $passwords = @{ admin = (New-RandomSecret); manager = (New-RandomSecret) }
    $passwords | ConvertTo-Json | Set-Content -LiteralPath $secretPath -Encoding UTF8
}
$env:Bootstrap__AdminPassword = $passwords.admin
$env:Bootstrap__ManagerPassword = $passwords.manager
Write-Host "Demo and API: http://localhost:$Port"
Write-Host "Swagger: http://localhost:$Port/swagger"
Write-Host "Admin:   $env:Bootstrap__AdminEmail  /  $env:Bootstrap__AdminPassword"
Write-Host "Manager: $env:Bootstrap__ManagerEmail  /  $env:Bootstrap__ManagerPassword"
Write-Host 'Register a client in the web interface.'
dotnet run --no-launch-profile --urls "http://localhost:$Port"
exit $LASTEXITCODE
