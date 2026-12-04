targetScope = 'subscription'
param groupName string
param location string
param tags object = { application: 'TicketFlow', environment: 'assessment' }

resource group 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: groupName
  location: location
  tags: tags
}
