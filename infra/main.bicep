targetScope = 'resourceGroup'

param location string = resourceGroup().location

param functionAppName string
param storageAccountName string
param cosmosAccountName string
param keyVaultName string
param appConfigName string
param tenantObjectId string
param cosmosLocation string = 'northeurope'

// Function App
module functionApp './functionApp.bicep' = {
  name: 'functionApp'
  params: {
    location: location
    functionAppName: functionAppName
    storageAccountName: storageAccountName
  }
}

// Cosmos DB
module cosmos './cosmos.bicep' = {
  name: 'cosmos'
  params: {
    location: cosmosLocation
    cosmosAccountName: cosmosAccountName
  }
}

// App Configuration
module appConfig './appConfig.bicep' = {
  name: 'appConfig'
  params: {
    location: location
    appConfigName: appConfigName
  }
}

// Key Vault (depends on function app identity)
module keyVault './keyVault.bicep' = {
  name: 'keyVault'
  params: {
    location: location
    keyVaultName: keyVaultName
    tenantObjectId: tenantObjectId
    functionPrincipalId: functionApp.outputs.functionPrincipalId
  }
}
