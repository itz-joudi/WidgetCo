// Azure SQL Database, FREE OFFER: General Purpose serverless (max 2 vCores), 100,000 vCore-seconds +
// 32 GB per month free. freeLimitExhaustionBehavior = AutoPause: when the free amount is used up the database
// PAUSES until next month instead of billing. Entra-only authentication: no SQL logins or passwords exist.
param location string
param suffix string
param tags object
param adminObjectId string
param adminLogin string
param clientIpAddress string

var databaseName = 'widgetco'

resource server 'Microsoft.Sql/servers@2023-08-01' = {
  name: 'sql-widgetco-${suffix}'
  location: location
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      principalType: 'User'
      login: adminLogin
      sid: adminObjectId
      tenantId: tenant().tenantId
    }
  }
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: server
  name: databaseName
  location: location
  tags: tags
  sku: { name: 'GP_S_Gen5', tier: 'GeneralPurpose', family: 'Gen5', capacity: 2 }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
    autoPauseDelay: 60 // pause after 1 idle hour: no vCore-seconds used while nobody calls the API
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368 // 32 GB = free limit
    requestedBackupStorageRedundancy: 'Local'
    zoneRedundant: false
  }
}

// "Allow Azure services": lets the App Service reach the server (its outbound IPs are only known after
// deployment). Defence in depth: without an Entra identity that is a database user, nobody can log in.
// Production: private endpoint + VNet integration instead.
resource allowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: server
  name: 'AllowAzureServices'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

resource allowClient 'Microsoft.Sql/servers/firewallRules@2023-08-01' = if (!empty(clientIpAddress)) {
  parent: server
  name: 'AllowDeployingClient'
  properties: { startIpAddress: clientIpAddress, endIpAddress: clientIpAddress }
}

output serverFqdn string = server.properties.fullyQualifiedDomainName
output databaseName string = databaseName
