targetScope = 'resourceGroup'

param location string = resourceGroup().location
param environmentName string
param registryName string
param sqlServerName string
param sqlDatabaseName string = 'TicketFlow'
param sqlAdmin string = 'ticketflow_admin'
@secure()
param sqlAdminPassword string
param pullIdentityName string
param networkName string
param networkCidr string = '10.42.0.0/24'
param appsSubnetCidr string = '10.42.0.0/26'
param endpointSubnetCidr string = '10.42.0.64/28'
@allowed(['Basic', 'Standard', 'Premium'])
param registrySku string = 'Basic'
param sqlSkuName string = 'Basic'
param sqlSkuTier string = 'Basic'
param sqlMaxSizeBytes int = 2147483648
param tags object = { application: 'TicketFlow', environment: 'assessment' }

resource registry 'Microsoft.ContainerRegistry/registries@2025-11-01' = {
  name: registryName
  location: location
  tags: tags
  sku: { name: registrySku }
  properties: {
    adminUserEnabled: false
    anonymousPullEnabled: false
    // The hosted runner needs the authenticated registry's public endpoint.
    publicNetworkAccess: 'Enabled'
    roleAssignmentMode: 'LegacyRegistryPermissions'
    policies: { azureADAuthenticationAsArmPolicy: { status: 'enabled' } }
  }
}

resource pullIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: pullIdentityName
  location: location
  tags: tags
}

resource pull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, pullIdentity.id, 'AcrPull')
  scope: registry
  properties: {
    principalId: pullIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
  }
}

resource network 'Microsoft.Network/virtualNetworks@2024-05-01' = {
  name: networkName
  location: location
  tags: tags
  properties: {
    addressSpace: { addressPrefixes: [networkCidr] }
    subnets: [
      {
        name: 'container-apps'
        properties: {
          addressPrefix: appsSubnetCidr
          delegations: [
            { name: 'container-apps', properties: { serviceName: 'Microsoft.App/environments' } }
          ]
        }
      }
      {
        name: 'sql-endpoint'
        properties: {
          addressPrefix: endpointSubnetCidr
          privateEndpointNetworkPolicies: 'Disabled'
        }
      }
    ]
  }
}

resource environment 'Microsoft.App/managedEnvironments@2025-01-01' = {
  name: environmentName
  location: location
  tags: tags
  properties: {
    vnetConfiguration: {
      infrastructureSubnetId: resourceId('Microsoft.Network/virtualNetworks/subnets', network.name, 'container-apps')
      internal: false
    }
    workloadProfiles: [{ name: 'Consumption', workloadProfileType: 'Consumption' }]
    appLogsConfiguration: { destination: 'none' }
  }
}

resource sql 'Microsoft.Sql/servers@2023-08-01' = {
  name: sqlServerName
  location: location
  tags: tags
  properties: {
    administratorLogin: sqlAdmin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Disabled'
  }
  resource database 'databases' = {
    name: sqlDatabaseName
    location: location
    tags: tags
    sku: { name: sqlSkuName, tier: sqlSkuTier }
    properties: {
      collation: 'SQL_Latin1_General_CP1_CI_AS'
      maxSizeBytes: sqlMaxSizeBytes
      requestedBackupStorageRedundancy: 'Local'
    }
  }
  resource policy 'connectionPolicies' = {
    name: 'Default'
    properties: { connectionType: 'Proxy' }
  }
}

resource zone 'Microsoft.Network/privateDnsZones@2020-06-01' = {
  name: 'privatelink${az.environment().suffixes.sqlServerHostname}'
  location: 'global'
  resource link 'virtualNetworkLinks' = {
    name: '${networkName}-sql'
    location: 'global'
    properties: {
      registrationEnabled: false
      virtualNetwork: { id: network.id }
    }
  }
}

resource endpoint 'Microsoft.Network/privateEndpoints@2024-05-01' = {
  name: '${sqlServerName}-endpoint'
  location: location
  tags: tags
  properties: {
    subnet: { id: resourceId('Microsoft.Network/virtualNetworks/subnets', network.name, 'sql-endpoint') }
    privateLinkServiceConnections: [
      { name: 'sql', properties: { privateLinkServiceId: sql.id, groupIds: ['sqlServer'] } }
    ]
  }
  resource dns 'privateDnsZoneGroups' = {
    name: 'default'
    properties: {
      privateDnsZoneConfigs: [{ name: 'sql', properties: { privateDnsZoneId: zone.id } }]
    }
  }
}

output registryHost string = registry.properties.loginServer
output environmentId string = environment.id
output environmentDomain string = environment.properties.defaultDomain
output pullIdentityId string = pullIdentity.id
output sqlHost string = sql.properties.fullyQualifiedDomainName
