// Log Analytics + workspace-based Application Insights. Ingestion of the first 5 GB/month is free; the
// DAILY CAP below makes sure a logging bug can never turn into a bill.
param location string
param suffix string
param tags object

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-widgetco-${suffix}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json('0.1') } // max 0.1 GB/day = 3 GB/month, inside the free 5 GB
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-widgetco-${suffix}'
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: workspace.id
  }
}

output appInsightsConnectionString string = appInsights.properties.ConnectionString
output appInsightsName string = appInsights.name
