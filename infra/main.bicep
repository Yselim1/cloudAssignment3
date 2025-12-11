targetScope = 'resourceGroup'

param location string = resourceGroup().location

param functionAppName string
param storageAccountName string
param cosmosAccountName string
param keyVaultName string
param appConfigName string
param tenantObjectId string
param cosmosLocation string

param existingPlanName string = 'EastUSPlan'

// 1. Cosmos DB 
module cosmos './cosmos.bicep' = {
  name: 'cosmos'
  params: {
    location: cosmosLocation
    cosmosAccountName: cosmosAccountName
  }
}

// 2. App Configuration 
module appConfig './appConfig.bicep' = {
  name: 'appConfig'
  params: {
    location: location
    appConfigName: appConfigName
  }
}

// 3. Function App 
module functionApp './functionApp.bicep' = {
  name: 'functionApp'
  params: {
    location: location
    functionAppName: functionAppName
    storageAccountName: storageAccountName
    appConfigName: appConfigName
    cosmosAccountName: cosmosAccountName
    appServicePlanName: existingPlanName
  }
  dependsOn: [
    cosmos
    appConfig
  ]
}

// 4. Key Vault 
module keyVault './keyVault.bicep' = {
  name: 'keyVault'
  params: {
    location: location
    keyVaultName: keyVaultName
    tenantObjectId: tenantObjectId
    functionPrincipalId: functionApp.outputs.functionPrincipalId
  }
}
