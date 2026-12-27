# Deploy Azure Blob Storage API

The canonical template is `NetCoreAzureBlobServiceAPI/infra/main.bicep`. It provisions a Windows .NET 10 App Service and plan, system-assigned managed identity, a storage account, account-scoped Storage Blob Data Contributor, a delegated App Service subnet, a private endpoint subnet, and Blob private DNS. Storage public network access and shared-key access are disabled. The old standalone `NetCoreAzureBlobServiceAPI/main.bicep` sample has been removed.

## Prerequisites

- .NET 10 SDK and Azure CLI with Bicep installed (`az bicep install`).
- A selected subscription and existing resource group.
- Contributor permission on the resource group and permission to create role assignments (for example, Role Based Access Control Administrator).
- A **single-tenant** Entra API registration exposing delegated `Files.Manage`, plus a client registration with consent to request it. Registrations are created separately, not by this template. Use the deployment tenant; the template configures `AzureAd__TenantId` from `tenant().tenantId`.

## Provision infrastructure

From the repository root, replace the parameter placeholders and choose globally unique storage account and app names:

```bash
az login
az account set --subscription '<subscription-id>'
az group create --name '<resource-group>' --location '<location>'
az bicep build --file NetCoreAzureBlobServiceAPI/infra/main.bicep
az deployment group create \
  --resource-group '<resource-group>' \
  --template-file NetCoreAzureBlobServiceAPI/infra/main.bicep \
  --parameters @NetCoreAzureBlobServiceAPI/infra/main.parameters.json
```

The default plan is PremiumV3 P1v3 and incurs Azure charges. Review the template and use your normal validation/what-if process before deploying to an existing environment. The parameter file is a sample, not a ready-to-run production configuration.

`BlobStorage__AccountUri`, `AzureAd__Instance`, `AzureAd__ClientId`, `AzureAd__Audience`, and `AzureAd__TenantId` are injected into App Service settings. App Service reaches storage through its dedicated VNet integration subnet and private DNS. The managed identity receives data access at the storage account scope. RBAC and private DNS may take time to propagate.

## Publish the application

Infrastructure deployment does not deploy the application binaries. From the repository root:

```bash
dotnet publish NetCoreAzureBlobServiceAPI/NetCoreAzureBlobServiceAPI.csproj -c Release -o /tmp/blob-api-publish
(cd /tmp/blob-api-publish && zip -r /tmp/blob-api.zip .)
az webapp deploy \
  --resource-group '<resource-group>' \
  --name '<appName>' \
  --src-path /tmp/blob-api.zip \
  --type zip
```

Use a fresh output directory for each release. App Service terminates HTTPS and runs the API on .NET 10. The published `web.config` and IIS server options allow a 100 MiB file plus multipart overhead. Keep any additional reverse-proxy limits consistent.

## Verify

1. Confirm `https://<appName>.azurewebsites.net/health` returns 200 after RBAC propagation.
2. Obtain a delegated user access token for this API with `Files.Manage`; verify a request without a token returns 401.
3. Upload, list, and download a supported file using the examples in the [root README](../../README.md). Verify its bytes match.
4. Use a different user token and verify the list is isolated. Check that missing scope returns 403 and missing blobs return 404.
5. Check App Service logs for storage failures; confirm the storage hostname resolves to the private endpoint from the integrated app.

For local development against this private account, use a machine with private network and DNS access. A public workstation cannot reach it. Never enable public access just to bypass a networking problem in production.

CI compiles/lints the template and runs mocked tests. It does not deploy or qualify this Azure environment.
