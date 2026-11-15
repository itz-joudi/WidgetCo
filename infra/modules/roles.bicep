// LEAST-PRIVILEGE data-plane access. Every identity gets only what its code actually does:
//
//   identity              Blob                 Queue                    Table              Cosmos
//   Web API               Data Contributor     Message SENDER only      Data Contributor   Data Contributor
//   Functions             Data Owner (host)    Data Contributor         -                  Data Contributor
//   Other department      -                    -                        READER on 'Users'  -
//
// The API can only SEND queue messages, never read or delete them; only the Functions consume them.
// The other department gets read access to exactly ONE table, not to the storage account (scenario S3).
param storageAccountName string
param cosmosAccountName string
param apiPrincipalId string
param functionPrincipalId string
param adminObjectId string
param usersTableReaderPrincipalId string

var role = {
  blobDataOwner: 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
  blobDataContributor: 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
  queueDataContributor: '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
  queueMessageSender: 'c6a89b2d-59bc-44d0-9896-0f6e12d7b80a'
  tableDataContributor: '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
  tableDataReader: '76199698-9eea-4c19-bc75-cec21354c6b6'
}

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' existing = {
  name: storageAccountName
}

resource usersTable 'Microsoft.Storage/storageAccounts/tableServices/tables@2023-05-01' existing = {
  name: '${storageAccountName}/default/Users'
}

resource cosmos 'Microsoft.DocumentDB/databaseAccounts@2024-11-15' existing = {
  name: cosmosAccountName
}

var storageAssignments = [
  { principalId: apiPrincipalId, roleId: role.blobDataContributor, type: 'ServicePrincipal' }
  { principalId: apiPrincipalId, roleId: role.queueMessageSender, type: 'ServicePrincipal' }
  { principalId: apiPrincipalId, roleId: role.tableDataContributor, type: 'ServicePrincipal' }
  { principalId: functionPrincipalId, roleId: role.blobDataOwner, type: 'ServicePrincipal' }
  { principalId: functionPrincipalId, roleId: role.queueDataContributor, type: 'ServicePrincipal' }
  // The person deploying: browse data in the portal / Storage Explorer during the demo.
  { principalId: adminObjectId, roleId: role.blobDataContributor, type: 'User' }
  { principalId: adminObjectId, roleId: role.queueDataContributor, type: 'User' }
  { principalId: adminObjectId, roleId: role.tableDataContributor, type: 'User' }
]

resource storageRoles 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for a in storageAssignments: {
  scope: storage
  name: guid(storage.id, a.principalId, a.roleId)
  properties: {
    principalId: a.principalId
    principalType: a.type
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', a.roleId)
  }
}]

// Scope = ONE table, not the account.
resource otherDepartmentReadsUsers 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(usersTableReaderPrincipalId)) {
  scope: usersTable
  name: guid(usersTable.id, usersTableReaderPrincipalId, role.tableDataReader)
  properties: {
    principalId: usersTableReaderPrincipalId
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', role.tableDataReader)
  }
}

// Cosmos DB data-plane RBAC (built-in "Cosmos DB Built-in Data Contributor": read/write items, no account changes).
var cosmosDataContributor = '${cosmos.id}/sqlRoleDefinitions/00000000-0000-0000-0000-000000000002'

resource cosmosRoles 'Microsoft.DocumentDB/databaseAccounts/sqlRoleAssignments@2024-11-15' = [for principalId in [apiPrincipalId, functionPrincipalId, adminObjectId]: {
  parent: cosmos
  name: guid(cosmos.id, principalId, 'data-contributor')
  properties: {
    principalId: principalId
    roleDefinitionId: cosmosDataContributor
    scope: cosmos.id
  }
}]
