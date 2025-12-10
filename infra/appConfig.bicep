targetScope = 'resourceGroup'

param location string = resourceGroup().location

param appConfigName string

// Azure App Configuration resource
resource appConfig 'Microsoft.AppConfiguration/configurationStores@2024-05-01' = {
  name: appConfigName
  location: location
  sku: {
    name: 'Standard'
  }
  properties: {}
}

// Outputs
output appConfigEndpoint string = appConfig.properties.endpoint
