param location string
param appName string
param environmentId string
param pullIdentityId string
param registryHost string
param image string
param revisionSuffix string
param frontend bool
param apiUpstream string = ''
@secure()
param connectionString string = ''
@secure()
param jwtSigningKey string = ''
param jwtIssuer string = 'TicketFlow.Azure'
param jwtAudience string = 'TicketFlow.Web'
@minValue(1)
@maxValue(60)
param jwtAccessTokenMinutes int = 30
param cpu string = '0.25'
param memory string = '0.5Gi'
@minValue(0)
param minReplicas int = 0
@minValue(1)
param maxReplicas int = 2
param tags object = { application: 'TicketFlow', environment: 'assessment' }

var port = frontend ? 80 : 8080
var path = frontend ? '/healthz' : '/health'

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: appName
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
      activeRevisionsMode: 'Single'
      maxInactiveRevisions: 5
      ingress: {
        external: frontend
        allowInsecure: false
        targetPort: port
        transport: 'http'
      }
      registries: [{ server: registryHost, identity: pullIdentityId }]
      secrets: frontend ? [] : [
        { name: 'sql-connection', value: connectionString }
        { name: 'jwt-key', value: jwtSigningKey }
      ]
    }
    template: {
      revisionSuffix: revisionSuffix
      containers: [
        {
          name: 'ticketflow'
          image: image
          resources: { cpu: json(cpu), memory: memory }
          env: frontend ? [
            { name: 'TICKETFLOW_API_UPSTREAM', value: apiUpstream }
          ] : [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__TicketTracker', secretRef: 'sql-connection' }
            { name: 'Jwt__SigningKey', secretRef: 'jwt-key' }
            { name: 'Jwt__Issuer', value: jwtIssuer }
            { name: 'Jwt__Audience', value: jwtAudience }
            { name: 'Jwt__AccessTokenMinutes', value: string(jwtAccessTokenMinutes) }
          ]
          probes: [
            {
              type: 'Startup'
              httpGet: { port: port, path: path }
              periodSeconds: 5
              failureThreshold: 24
            }
            {
              type: 'Readiness'
              httpGet: { port: port, path: path }
              periodSeconds: 5
            }
            {
              type: 'Liveness'
              httpGet: { port: port, path: path }
              periodSeconds: 10
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
      }
    }
  }
}

output fqdn string = app.properties.configuration.ingress.fqdn
