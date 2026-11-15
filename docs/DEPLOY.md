# Deploy to Azure (and delete again)

Everything runs on free tiers / free grants (see [infra/main.bicep](../infra/main.bicep)). Expected cost: about €0.
Region: one of the regions Azure for Students allows (`italynorth` is used here: Azure for Students has 0 App Service quota in germanywestcentral and polandcentral).
Run from the repository root in PowerShell, logged in with `az login`.

## 1. One-time per subscription

```powershell
foreach ($p in 'Microsoft.DocumentDB','Microsoft.Sql','Microsoft.Web','Microsoft.Insights') { az provider register -n $p }
```

## 2. Infrastructure (about 10 minutes)

```powershell
$env:WIDGETCO_ADMIN_OBJECT_ID = az ad signed-in-user show --query id -o tsv
$env:WIDGETCO_ADMIN_LOGIN     = az ad signed-in-user show --query userPrincipalName -o tsv
$env:WIDGETCO_CLIENT_IP       = (Invoke-RestMethod https://api.ipify.org)

az group create -n rg-widgetco-poc -l italynorth
az deployment group create -g rg-widgetco-poc -n widgetco-main -f infra/main.bicep -p infra/main.bicepparam

# Read the generated names
$o = az deployment group show -g rg-widgetco-poc -n widgetco-main --query properties.outputs | ConvertFrom-Json
$o.apiUrl.value; $o.apiAppName.value; $o.functionAppName.value; $o.sqlServerFqdn.value
```

## 3. Database schema, seed data and app access

```powershell
./scripts/setup-azure-sql.ps1 -Server $o.sqlServerFqdn.value -ApiIdentityName $o.apiAppName.value
```

## 4. Publish the code

```powershell
# Web API -> App Service. Zip with tar (forward slashes): Compress-Archive in Windows PowerShell 5.1 writes
# backslashes into the zip, which Linux App Service cannot unpack correctly.
dotnet publish src/WidgetCo.Api -c Release -o artifacts/api
Push-Location artifacts/api; tar -a -c -f ../api.zip *; Pop-Location
az webapp deploy -g rg-widgetco-poc -n $o.apiAppName.value --src-path artifacts/api.zip --type zip

# Functions -> Flex Consumption. Core Tools builds, uploads and lists the 3 functions
# (`az functionapp deployment source config-zip` did not work reliably for Flex).
Push-Location src/WidgetCo.Functions
func azure functionapp publish $o.functionAppName.value --dotnet-isolated
Pop-Location
```

The first request after a while can take ~60 s: App Service F1 has no "Always On" and Flex scales to zero.

## 5. Demo

- API docs: `<apiUrl>/scalar`
- In [requests.http](../requests.http) set `@baseUrl` to the `apiUrl` output and run the requests in order.
- RU charges and latencies: see the queries at the bottom of [MEASUREMENTS.md](MEASUREMENTS.md)
  (portal: Application Insights -> Logs). The measured results of 15 Nov 2026 are in that file too.

## 6. Delete everything (stops all cost)

```powershell
az group delete -n rg-widgetco-poc --yes --no-wait
```

Cosmos DB free tier is "one per subscription": after deleting the resource group the free tier becomes available again.
