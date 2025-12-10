targetScope = 'resourceGroup'

param location string = resourceGroup().location
param storageAccountName string
param functionAppName string

// Storage Account
resource storage 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: storageAccountName
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
}

// Function App – Flex Consumption (NO serverfarm)
resource functionApp 'Microsoft.Web/sites@2023-01-01' = {
  name: functionAppName
  location: location
  kind: 'functionapp,linux'
  properties: {
    siteConfig: {
      linuxFxVersion: 'Python|3.11'
    }
    httpsOnly: true
  }
}

// App Settings
resource appSettings 'Microsoft.Web/sites/config@2023-01-01' = {
  parent: functionApp
  name: 'appsettings'
  properties: {
    AzureWebJobsStorage: storage.listKeys().keys[0].value
    FUNCTIONS_WORKER_RUNTIME: 'python'
    WEBSITE_RUN_FROM_PACKAGE: '1'
  }
}
output functionAppId string = functionApp.id
output functionPrincipalId string = functionApp.identity.principalId
