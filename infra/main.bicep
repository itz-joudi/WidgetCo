// =====================================================================================================
// WidgetCo PoC: all Azure resources, ZERO-COST configuration (Azure for Students).
//
//   az group create -n rg-widgetco-poc -l italynorth
//   az deployment group create -g rg-widgetco-poc -f infra/main.bicep -p infra/main.bicepparam
//
// Every resource uses a free tier / free grant; see docs/DATA-DESIGN.md for the production sizing.
// Authentication: MANAGED IDENTITY everywhere (no keys or passwords in app settings):
//   - Cosmos DB local (key) auth disabled, Azure SQL Entra-only, Storage shared-key access disabled.
// =====================================================================================================
targetScope = 'resourceGroup'

@description('Region. Azure for Students only allows: norwayeast, polandcentral, germanywestcentral, italynorth, austriaeast.')
@allowed(['italynorth', 'austriaeast', 'norwayeast', 'germanywestcentral', 'polandcentral'])
param location string = 'italynorth'

@description('Object id of the person deploying (Entra ID). Becomes SQL Entra admin and gets data access for demos.')
param adminObjectId string

@description('UPN of that person (shown as SQL admin login).')
param adminLogin string

@description('Your public IP, allowed through the SQL firewall to run the EF Core migration. Empty = no client rule.')
param clientIpAddress string = ''

@description('Optional: principal (e.g. a group) of the OTHER Wiley and Co department that may READ the Users table only.')
param usersTableReaderPrincipalId string = ''

var suffix = uniqueString(resourceGroup().id)
var tags = { project: 'widgetco-poc', course: 'cloud-databases', costProfile: 'free-tier-only' }

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring'
  params: { location: location, suffix: suffix, tags: tags }
}

module storage 'modules/storage.bicep' = {
  name: 'storage'
  params: { location: location, suffix: suffix, tags: tags }
}

module cosmos 'modules/cosmos.bicep' = {
  name: 'cosmos'
  params: { location: location, suffix: suffix, tags: tags }
}

module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    location: location
    suffix: suffix
    tags: tags
    adminObjectId: adminObjectId
    adminLogin: adminLogin
    clientIpAddress: clientIpAddress
  }
}

module apps 'modules/apps.bicep' = {
  name: 'apps'
  params: {
    location: location
    suffix: suffix
    tags: tags
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    storageAccountName: storage.outputs.accountName
    storageBlobEndpoint: storage.outputs.blobEndpoint
    cosmosEndpoint: cosmos.outputs.endpoint
    cosmosDatabaseName: cosmos.outputs.databaseName
    sqlServerFqdn: sql.outputs.serverFqdn
    sqlDatabaseName: sql.outputs.databaseName
  }
}

// Least-privilege data-plane roles, one set per identity (see modules/roles.bicep).
module roles 'modules/roles.bicep' = {
  name: 'roles'
  params: {
    storageAccountName: storage.outputs.accountName
    cosmosAccountName: cosmos.outputs.accountName
    apiPrincipalId: apps.outputs.apiPrincipalId
    functionPrincipalId: apps.outputs.functionPrincipalId
    adminObjectId: adminObjectId
    usersTableReaderPrincipalId: usersTableReaderPrincipalId
  }
}

output apiUrl string = 'https://${apps.outputs.apiHostName}'
output apiAppName string = apps.outputs.apiAppName
output functionAppName string = apps.outputs.functionAppName
output sqlServerFqdn string = sql.outputs.serverFqdn
output sqlDatabaseName string = sql.outputs.databaseName
output cosmosEndpoint string = cosmos.outputs.endpoint
output storageAccountName string = storage.outputs.accountName
output appInsightsName string = monitoring.outputs.appInsightsName
