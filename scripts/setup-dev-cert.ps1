# LOCAL DEVELOPMENT ONLY. Lets the Cosmos DB emulator serve HTTPS with YOUR ASP.NET Core development certificate
# (CN=localhost), which `dotnet dev-certs https --trust` already made trusted for your Windows user.
# Why: the Azure Functions host (Cosmos change-feed trigger) validates TLS certificates and does not trust the
# emulator's built-in certificate. Reusing the dev certificate means no new root certificate is trusted, and our
# own code never has to switch certificate validation off.
#
# Run once after cloning (before `docker compose up -d`):   ./scripts/setup-dev-cert.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$certDir = Join-Path $root '.certs'          # git-ignored
$pfx = Join-Path $certDir 'cosmos-emulator.pfx'
$envFile = Join-Path $root '.env'            # git-ignored

dotnet dev-certs https --check --trust | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Trusting the ASP.NET Core development certificate (Windows asks for confirmation)...'
    dotnet dev-certs https --trust | Out-Null
}

New-Item -ItemType Directory -Force $certDir | Out-Null
$password = -join ((1..32) | ForEach-Object { '{0:x}' -f (Get-Random -Maximum 16) })
dotnet dev-certs https --export-path $pfx --password $password | Out-Null
if (-not (Test-Path $pfx)) { throw 'Exporting the development certificate failed.' }

if (-not (Test-Path $envFile)) { throw '.env not found: copy .env.example to .env first.' }
$lines = @(Get-Content $envFile | Where-Object { $_ -notmatch '^COSMOS_CERT_PASSWORD=' }) + "COSMOS_CERT_PASSWORD=$password"
Set-Content -Path $envFile -Value $lines -Encoding ascii

Write-Host "Exported dev certificate to $pfx and stored its password in .env."
Write-Host 'Now (re)create the emulator: docker compose up -d --force-recreate cosmos'
