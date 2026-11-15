# Stores the LOCAL connection strings in dotnet user-secrets (outside the repo, per Windows user).
# Run once after cloning, after creating .env:   ./scripts/set-dev-secrets.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$api  = Join-Path $root 'src/WidgetCo.Api'

$envLine = Get-Content (Join-Path $root '.env') | Where-Object { $_ -match '^SA_PASSWORD=' } | Select-Object -First 1
if (-not $envLine) { throw 'SA_PASSWORD not found in .env (copy .env.example to .env first).' }
$saPassword = $envLine.Substring('SA_PASSWORD='.Length)

$sql = "Server=localhost,1433;Database=WidgetCo;User Id=sa;Password=$saPassword;TrustServerCertificate=True;Encrypt=True"

# The Cosmos emulator key below is Microsoft's well-known, PUBLIC emulator key (identical on every machine,
# documented at https://learn.microsoft.com/azure/cosmos-db/emulator). It is not a secret and only works
# against localhost. Azure uses managed identity instead, so no real key is ever configured.
$emulatorKey = 'C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw=='
$cosmos = "AccountEndpoint=https://localhost:8081/;AccountKey=$emulatorKey;"

dotnet user-secrets set 'Sql:ConnectionString' $sql --project $api | Out-Null
dotnet user-secrets set 'Cosmos:ConnectionString' $cosmos --project $api | Out-Null
Write-Host 'User-secrets set for WidgetCo.Api (Sql:ConnectionString, Cosmos:ConnectionString).'

# Functions read their settings from local.settings.json (git-ignored): generate it from the example.
$functions = Join-Path $root 'src/WidgetCo.Functions'
$example = Get-Content (Join-Path $functions 'local.settings.example.json') -Raw
$settings = $example -replace '<public Cosmos emulator key, see scripts/set-dev-secrets.ps1>', $emulatorKey
Set-Content -Path (Join-Path $functions 'local.settings.json') -Value $settings -Encoding utf8
Write-Host 'Generated src/WidgetCo.Functions/local.settings.json (git-ignored).'
