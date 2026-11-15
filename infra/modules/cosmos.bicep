// Cosmos DB for NoSQL. FREE TIER: the first 1000 RU/s and 25 GB of the account are free.
// totalThroughputLimit = 1000 is a hard cap: nothing (not even a mistake) can provision more RU/s than is free.
// Same containers, partition keys and indexing policies as Infrastructure/Cosmos/CosmosContainers.cs.
param location string
param suffix string
param tags object

var databaseName = 'widgetco'

resource account 'Microsoft.DocumentDB/databaseAccounts@2024-11-15' = {
  name: 'cosmos-widgetco-${suffix}'
  location: location
  tags: tags
  kind: 'GlobalDocumentDB'
  properties: {
    databaseAccountOfferType: 'Standard'
    enableFreeTier: true
    capacity: { totalThroughputLimit: 1000 }
    consistencyPolicy: { defaultConsistencyLevel: 'Session' } // read-your-own-writes per client session, cheapest reads
    locations: [{ locationName: location, failoverPriority: 0, isZoneRedundant: false }]
    disableLocalAuth: true // no account keys: Entra ID (managed identity) only
    minimalTlsVersion: 'Tls12'
  }
}

// SHARED throughput: one 1000 RU/s pool for all containers (= the free-tier allowance).
// Production: 'orders' gets its own autoscale throughput (see DATA-DESIGN.md).
resource database 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases@2024-11-15' = {
  parent: account
  name: databaseName
  properties: {
    resource: { id: databaseName }
    options: { throughput: 1000 }
  }
}

// Opt-in indexing: exclude everything, include only what we filter or sort on (cheaper writes).
var containers = [
  { name: 'orders', partitionKey: '/customerId', indexed: ['/customerId/?', '/orderDate/?', '/status/?'] }
  { name: 'order-processing', partitionKey: '/shippedDay', indexed: ['/processingMinutes/?'] }
  { name: 'reviews', partitionKey: '/productId', indexed: ['/productId/?', '/createdUtc/?', '/rating/?'] }
]

resource dataContainers 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2024-11-15' = [for c in containers: {
  parent: database
  name: c.name
  properties: {
    resource: {
      id: c.name
      partitionKey: { paths: [c.partitionKey], kind: 'Hash', version: 2 }
      indexingPolicy: {
        indexingMode: 'consistent'
        automatic: true
        includedPaths: [for p in c.indexed: { path: p }]
        excludedPaths: [{ path: '/*' }, { path: '/"_etag"/?' }]
      }
    }
  }
}]

// Change-feed trigger bookkeeping.
resource leases 'Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers@2024-11-15' = {
  parent: database
  name: 'leases'
  properties: {
    resource: {
      id: 'leases'
      partitionKey: { paths: ['/id'], kind: 'Hash', version: 2 }
    }
  }
}

output accountName string = account.name
output endpoint string = account.properties.documentEndpoint
output databaseName string = databaseName
