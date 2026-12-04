param location string
param jobName string
param environmentId string
param pullIdentityId string
param registryHost string
param image string
param operation string = '--migrate'
@secure()
param connectionString string
@secure()
param runtimePassword string = ''
param reviewerEmail string = ''
param reviewerDisplayName string = ''
@secure()
param reviewerPassword string = ''
param tags object = { application: 'TicketFlow', environment: 'assessment' }

var migration = operation == '--migrate'

resource job 'Microsoft.App/jobs@2025-01-01' = {
  name: jobName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${pullIdentityId}': {} }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 600
      replicaRetryLimit: 0
      manualTriggerConfig: { parallelism: 1, replicaCompletionCount: 1 }
      registries: [{ server: registryHost, identity: pullIdentityId }]
      secrets: concat(
        [{ name: 'sql-connection', value: connectionString }],
        migration ? [{ name: 'runtime-password', value: runtimePassword }]
          : [{ name: 'reviewer-password', value: reviewerPassword }]
      )
    }
    template: {
      containers: [
        {
          name: 'ticketflow-task'
          image: image
          args: [operation]
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: concat(
            [{ name: 'ConnectionStrings__TicketTracker', secretRef: 'sql-connection' }],
            migration ? [{ name: 'AzureSql__RuntimePassword', secretRef: 'runtime-password' }]
              : [
                { name: 'DemoUser__Email', value: reviewerEmail }
                { name: 'DemoUser__DisplayName', value: reviewerDisplayName }
                { name: 'DemoUser__Password', secretRef: 'reviewer-password' }
              ]
          )
        }
      ]
    }
  }
}
