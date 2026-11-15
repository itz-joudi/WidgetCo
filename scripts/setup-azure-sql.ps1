# Applies the catalog schema + seed (idempotent EF Core script) to Azure SQL and gives the app identities access.
# Authenticates with YOUR Entra ID login (az login): the server is Entra-only, no SQL passwords exist.
#
#   ./scripts/setup-azure-sql.ps1 -Server sql-widgetco-xxxx.database.windows.net -ApiIdentityName app-widgetco-api-xxxx
param(
    [Parameter(Mandatory)] [string]$Server,
    [Parameter(Mandatory)] [string]$ApiIdentityName,
    [string]$Database = 'widgetco'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

$token = az account get-access-token --resource https://database.windows.net/ --query accessToken -o tsv
if (-not $token) { throw 'Could not get an Entra token. Run az login first.' }

function Invoke-Sql([System.Data.SqlClient.SqlConnection]$connection, [string]$sql) {
    $command = $connection.CreateCommand()
    $command.CommandText = $sql
    $command.CommandTimeout = 120
    [void]$command.ExecuteNonQuery()
}

$connection = New-Object System.Data.SqlClient.SqlConnection("Server=tcp:$Server,1433;Database=$Database;Encrypt=True;Connect Timeout=90")
$connection.AccessToken = $token
Write-Host "Connecting to $Server/$Database (a paused serverless database can take up to a minute to resume)..."
$connection.Open()

# 1. Schema + seed data. The script is idempotent: running it twice changes nothing.
$script = Get-Content (Join-Path $root 'infra/sql/catalog-migration.sql') -Raw
$batches = [regex]::Split($script, '^\s*GO\s*$', [System.Text.RegularExpressions.RegexOptions]::Multiline) | Where-Object { $_.Trim() }
foreach ($batch in $batches) { Invoke-Sql $connection $batch }
Write-Host "Applied $($batches.Count) migration batches."

# 2. Contained database user for the API's managed identity, with read/write on the data only (no DDL rights).
Invoke-Sql $connection @"
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$ApiIdentityName')
    CREATE USER [$ApiIdentityName] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [$ApiIdentityName];
ALTER ROLE db_datawriter ADD MEMBER [$ApiIdentityName];
"@
Write-Host "Database user [$ApiIdentityName] has db_datareader + db_datawriter."

$count = $connection.CreateCommand(); $count.CommandText = 'SELECT COUNT(*) FROM dbo.Products'
Write-Host "Products in catalog: $($count.ExecuteScalar())"
$connection.Close()
