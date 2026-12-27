# Azure Blob Storage API

A .NET 10 Web API for uploading, listing, and streaming downloads from Azure Blob Storage. Microsoft Entra ID authenticates callers, the delegated `Files.Manage` scope authorizes requests, and each user's `oid` claim selects their container.

**[Project site and API reference](https://codedriverepeat.github.io/AzureBlobStorageAPI/)** · [Deployment guide](NetCoreAzureBlobServiceAPI/infra/README-DEPLOYMENT.md) · [Infrastructure reference](README-INFRA.md)

## Run locally

Install the .NET 10 SDK and Azure CLI. Create a single-tenant Entra API app registration exposing the delegated `Files.Manage` scope, register a client that requests it, and grant consent. Use an Azure storage account reachable from your development machine and assign your signed-in identity **Storage Blob Data Contributor** on that account.

```bash
git clone https://github.com/CodeDriveRepeat/AzureBlobStorageAPI.git
cd AzureBlobStorageAPI
az login
export BlobStorage__AccountUri="https://<account>.blob.core.windows.net/"
export AzureAd__TenantId="<tenant-id>"
export AzureAd__ClientId="<api-client-id>"
export AzureAd__Audience="api://<api-client-id>"
dotnet restore
dotnet test
dotnet run --project NetCoreAzureBlobServiceAPI --launch-profile NetCoreAzureBlobServiceAPI
```

The launch profile uses Development, HTTPS at `https://localhost:7014`, and Swagger at `/swagger`. Set up a trusted development certificate with `dotnet dev-certs https --trust` on supported systems. On Linux, follow the SDK's certificate trust instructions for your browser/distribution. In production, Swagger is disabled. `GET /health` checks Blob Storage connectivity and returns 503 when storage is unavailable.

Configuration uses `AzureAd:Instance` (defaults to `https://login.microsoftonline.com/`), `AzureAd:TenantId`, `AzureAd:ClientId`, `AzureAd:Audience`, and `BlobStorage:AccountUri`. Environment variables use double underscores. Storage access uses `DefaultAzureCredential` (Azure CLI credentials locally, managed identity on App Service); storage keys, client secrets, and connection strings are not API request parameters. Azurite is not configured by this authentication path.

## API

Set `API_URL` to your API's HTTPS origin and `TOKEN` to a delegated access token issued for this API with `Files.Manage` and `oid`. App-only tokens are not supported. Tokens may contain other scopes alongside `Files.Manage`.

| Method | Route | Input | Success |
| --- | --- | --- | --- |
| POST | `/api/FileManager/upload` | Multipart field `file` | `{ "blobUri": "https://…", "message": "File uploaded successfully." }` |
| GET | `/api/FileManager/list` | None | `[{ "name": "…guid….txt", "url": "https://…" }]` |
| GET | `/api/FileManager/download` | Query `blobName` | Binary attachment |

```bash
curl --fail-with-body "$API_URL/api/FileManager/upload" \
  -H "Authorization: Bearer $TOKEN" -F "file=@report.csv"

curl --fail-with-body "$API_URL/api/FileManager/list" \
  -H "Authorization: Bearer $TOKEN"

curl --fail-with-body --get "$API_URL/api/FileManager/download" \
  -H "Authorization: Bearer $TOKEN" \
  --data-urlencode "blobName=<name-from-list>" --output downloaded.csv
```

Uploads must be non-empty and no larger than **100 MiB (104,857,600 bytes)**. Supported extensions are `.txt`, `.csv`, `.xls`, `.xlsx`, `.json`, and `.xml`, case insensitive. Validation checks extension and size; it does not inspect content or scan for malware. Blob names use a GUID plus the original extension; original filenames are not retained.

Containers use `<lowercase-oid>-container`. Keep the API single-tenant; container names do not include a tenant ID. Existing container naming is preserved. An uncreated container lists as `[]`. Returned storage URLs are identifiers, not public download links; use the API to download private blobs.

Errors: 400 invalid input, 401 missing/invalid authentication or missing `oid`, 403 missing scope, 404 missing blob, and 500 storage/unexpected failure. Oversized requests may be rejected by the server with 413 (IIS request filtering may use 404.13). Kestrel, IIS, and multipart limits are configured for the file limit plus request overhead; configure any external proxy consistently.

## Deploy

Use the [canonical modular Bicep template](NetCoreAzureBlobServiceAPI/infra/main.bicep). It provisions Windows App Service for .NET 10, managed identity, account-scoped storage RBAC, VNet integration, private Blob endpoint and DNS, and disables public storage network access and shared-key access. Entra registrations are created separately. See the [deployment guide](NetCoreAzureBlobServiceAPI/infra/README-DEPLOYMENT.md) for infrastructure and application publication.

For container hosting, build from the repository root:

```bash
docker build -f NetCoreAzureBlobServiceAPI/Dockerfile -t azure-blob-api .
```

The .NET 10 image runs as the unprivileged `app` user on port 8080. Supply the same configuration and a usable Azure credential at runtime. Terminate HTTPS at your host and configure forwarding as appropriate.

## Checks and project site

```bash
dotnet build --configuration Release
dotnet test --configuration Release
dotnet format NetCoreAzureBlobServiceAPI.sln --verify-no-changes
az bicep build --file NetCoreAzureBlobServiceAPI/infra/main.bicep
```

Tests use mocked storage and locally signed tokens with the production bearer middleware. They do not require live Azure resources. CI builds and runs unit tests on Linux and Windows, then runs HTTP integration tests on Linux. Infrastructure CI compiles and lints Bicep; it does not perform an Azure deployment, ARM validation, or what-if.

The static project site lives in `docs/` and publishes through `.github/workflows/pages.yml`. GitHub Pages hosts documentation; host the .NET API separately. Preview the site with `python3 -m http.server 8000 --directory docs`.

[Contributions](CONTRIBUTING.md) are welcome. Report security issues privately to maintainers. Licensed under [MIT](LICENSE).

[View this repository on GitDiagram](https://gitdiagram.com/CodeDriveRepeat/AzureBlobStorageAPI)
