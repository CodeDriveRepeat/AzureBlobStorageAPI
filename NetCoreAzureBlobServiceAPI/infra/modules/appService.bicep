// Module for provisioning Azure App Service with Managed Identity
param appName string
param location string = resourceGroup().location
param skuName string = 'P1v3'
param skuTier string = 'PremiumV3'
param integrationSubnetId string

@description('Optional app settings to merge in.')
param appSettings object = {}

resource plan 'Microsoft.Web/serverfarms@2023-01-01' = {
  name: '${appName}-plan'
  location: location
  sku: {
    name: skuName
    tier: skuTier
  }
}

resource site 'Microsoft.Web/sites@2023-01-01' = {
  name: appName
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    virtualNetworkSubnetId: integrationSubnetId
    siteConfig: {
      netFrameworkVersion: 'v10.0'
      alwaysOn: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
    }
  }
}

resource cfg 'Microsoft.Web/sites/config@2023-01-01' = {
  parent: site
  name: 'appsettings'
  properties: appSettings
}

output webAppId string = site.id
output principalId string = site.identity.principalId
output defaultHostname string = site.properties.defaultHostName
