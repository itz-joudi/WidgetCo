// Compute: the Web API on App Service (Linux, F1 = free) and the Functions on Flex Consumption
// (free monthly grant of 100,000 GB-s + 250,000 executions, no always-ready instances = no idle cost).
// Both use a SYSTEM-ASSIGNED MANAGED IDENTITY; app settings contain endpoints only, no secrets.
param location string
param suffix string
param tags object
param appInsightsConnectionString string
param storageAccountName string
param storageBlobEndpoint string
param cosmosEndpoint string
param cosmosDatabaseName string
param sqlServerFqdn string
param sqlDatabaseName string

// ---------------- Web API ----------------
resource apiPlan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'asp-widgetco-api-${suffix}'
  location: location
  tags: tags
  kind: 'linux'
  sku: { name: 'F1', tier: 'Free' } // free: 60 CPU-minutes/day, no Always On (fine for a PoC demo)
  properties: { reserved: true }
}

resource api 'Microsoft.Web/sites@2024-04-01' = {
  name: 'app-widgetco-api-${suffix}'
  location: location
  tags: tags
  kind: 'app,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: apiPlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: false
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsightsConnectionString }
        { name: 'Features__ApiDocs', value: 'true' } // show /scalar in the PoC demo
        // Entra ID auth with the app's managed identity: this connection string contains no password.
        { name: 'Sql__ConnectionString', value: 'Server=tcp:${sqlServerFqdn},1433;Database=${sqlDatabaseName};Authentication=Active Directory Managed Identity;Encrypt=True;Connect Timeout=60' }
        { name: 'Cosmos__AccountEndpoint', value: cosmosEndpoint }
        { name: 'Cosmos__DatabaseName', value: cosmosDatabaseName }
        { name: 'Storage__AccountName', value: storageAccountName }
      ]
    }
  }
}

// ---------------- Functions (Flex Consumption) ----------------
resource functionPlan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'asp-widgetco-func-${suffix}'
  location: location
  tags: tags
  kind: 'functionapp'
  sku: { name: 'FC1', tier: 'FlexConsumption' }
  properties: { reserved: true }
}

resource functionApp 'Microsoft.Web/sites@2024-04-01' = {
  name: 'func-widgetco-${suffix}'
  location: location
  tags: tags
  kind: 'functionapp,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: functionPlan.id
    httpsOnly: true
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storageBlobEndpoint}deployments'
          authentication: { type: 'SystemAssignedIdentity' }
        }
      }
      scaleAndConcurrency: {
        // The scale-out ceiling = the outer throttle of queue-based load leveling (40 is the Flex minimum).
        maximumInstanceCount: 40
        instanceMemoryMB: 2048
      }
      runtime: { name: 'dotnet-isolated', version: '10.0' }
    }
    siteConfig: {
      minTlsVersion: '1.2'
      appSettings: [
        // Identity-based host storage + queue trigger connection (no connection string / key).
        { name: 'AzureWebJobsStorage__accountName', value: storageAccountName }
        // Identity-based change-feed trigger connection.
        { name: 'CosmosDb__accountEndpoint', value: cosmosEndpoint }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsightsConnectionString }
        { name: 'Cosmos__AccountEndpoint', value: cosmosEndpoint }
        { name: 'Cosmos__DatabaseName', value: cosmosDatabaseName }
        { name: 'Storage__AccountName', value: storageAccountName }
      ]
    }
  }
}

output apiAppName string = api.name
output apiHostName string = api.properties.defaultHostName
output apiPrincipalId string = api.identity.principalId
output functionAppName string = functionApp.name
output functionPrincipalId string = functionApp.identity.principalId
