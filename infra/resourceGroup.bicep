targetScope = 'subscription'

param resourceGroupName string
param location string = 'westeurope'

resource rg 'Microsoft.Resources/resourceGroups@2023-07-01' = {
  name: resourceGroupName
  location: location
}

output rgName string = rg.name
output rgLocation string = rg.location
