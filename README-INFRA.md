# Infrastructure reference

The supported entry point is [`NetCoreAzureBlobServiceAPI/infra/main.bicep`](NetCoreAzureBlobServiceAPI/infra/main.bicep). Follow the [deployment guide](NetCoreAzureBlobServiceAPI/infra/README-DEPLOYMENT.md) for prerequisites, parameters, publishing application binaries, and runtime verification.

| Module | Responsibility |
| --- | --- |
| `storageAccount.bicep` | Blob account with TLS 1.2+, HTTPS only, public blob access disabled, public network access disabled, and shared keys disabled |
| `vnet.bicep` | Separate private endpoint and delegated App Service integration subnets |
| `privateEndpointBlob.bicep` | Blob private endpoint and private DNS zone group |
| `privateDnsZoneBlob.bicep` | Blob private DNS zone and link to the VNet |
| `appService.bicep` | Windows .NET 10 App Service, system-assigned managed identity, VNet integration, and application settings |
| `rbacBlobContributor.bicep` | Storage Blob Data Contributor assignment scoped to the selected storage account |

The `aadApiApp.bicep` and `aadConsumerApp.bicep` files are historical placeholders. They create no resources. Create single-tenant Entra registrations separately; expose and consent to delegated `Files.Manage`. The deployed API accepts tokens from the deployment tenant and uses the `oid` claim for existing per-user container names.

The client calls App Service over HTTPS with a delegated token. The API validates the token, scope, and caller identity. It accesses Blob Storage with its managed identity through VNet integration and the private endpoint. Returned blob URLs do not grant direct access.

If storage operations fail, check managed identity role assignment and propagation, the app's integration subnet, private DNS resolution, the private endpoint connection, and injected configuration. Check `/health` for readiness. Use a development machine connected to the private network to access this storage account locally.

The checked-in `infra/main.json` is generated from the canonical Bicep entry point. Regenerate it after template changes. Infrastructure CI builds and lints Bicep without Azure credentials; it does not run ARM validation, what-if, or live deployment tests.
