targetScope = 'resourceGroup'

param location string = resourceGroup().location

param keyVaultName string

param tenantObjectId string

param functionPrincipalId string


// Key Vault
resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    accessPolicies: [
      {
        tenantId: subscription().tenantId
        objectId: tenantObjectId
        permissions: {
          secrets: [
            'get'
            'set'
            'list'
          ]
        }
      }
    ]
    enabledForDeployment: true
    enableSoftDelete: true
  }
}
