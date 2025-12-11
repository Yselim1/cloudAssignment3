targetScope = 'resourceGroup'

param location string = resourceGroup().location
param storageAccountName string
param functionAppName string
param appConfigName string
param cosmosAccountName string
param appServicePlanName string 

// 1. Storage Account (Still need to create/reference this)
resource storage 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: storageAccountName
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
}

// 2. REFERENCE THE EXISTING PLAN
resource consumptionPlan 'Microsoft.Web/serverfarms@2022-03-01' existing = {
  name: appServicePlanName
}

// 3. Function App (Windows - .NET 8 Isolated)
resource functionApp 'Microsoft.Web/sites@2023-01-01' = {
  name: functionAppName
  location: location
  kind: 'functionapp'
  properties: {
    serverFarmId: consumptionPlan.id  // Links to your 'EastUSPlan'
    siteConfig: {
      netFrameworkVersion: 'v8.0'
      use32BitWorkerProcess: true
      appSettings: [
        {
          name: 'AzureWebJobsStorage'
          value: 'DefaultEndpointsProtocol=https;AccountName=${storage.name};AccountKey=${storage.listKeys().keys[0].value};EndpointSuffix=core.windows.net'
        }
        {
          name: 'WEBSITE_RUN_FROM_PACKAGE'
          value: '1'
        }
        {
          name: 'FUNCTIONS_WORKER_RUNTIME'
          value: 'dotnet-isolated' 
        }
        {
          name: 'ScheduleTriggerTime'
          value: '0 */5 * * * *'
        }
        {
           name: 'AppConfigConnectionString'
           value: listKeys(resourceId('Microsoft.AppConfiguration/configurationStores', appConfigName), '2023-03-01').value[0].connectionString
        }
        {
           name: 'CosmosDbConnectionString'
           value: listConnectionStrings(resourceId('Microsoft.DocumentDB/databaseAccounts', cosmosAccountName), '2023-11-15').connectionStrings[0].connectionString
        }
      ]
    }
    httpsOnly: true
  }
  identity: {
    type: 'SystemAssigned'
  }
}

output functionAppId string = functionApp.id
output functionPrincipalId string = functionApp.identity.principalId
