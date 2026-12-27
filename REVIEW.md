# Functionality review

Reviewed the HTTP controller, file management service, storage repository, configuration, tests, container image, Bicep deployment, and documentation on 2026-12-27. Baseline: `be6a4de` (14 tests passing).

## Findings addressed

| Priority | Finding and impact | Change |
| --- | --- | --- |
| High | Exact `scp` claim matching rejects valid tokens containing additional scopes; inbound claim mapping can also change the `oid`/`scp` names used by the API. | Preserve Entra claim names and use Microsoft.Identity.Web's scope requirement, with authentication required. Test single/multiple scopes, wrong scope, wrong audience, expired token, missing token and missing `oid`. |
| High | Integration authentication automatically succeeded on every request, so tests could not verify access boundaries. | Use production bearer middleware with a local test issuer/key. Exercise HTTP uploads, lists, downloads, isolation and errors against mocked storage. Remove the unused competing test factory. |
| High | The request body cap equaled the maximum file size, excluding multipart overhead; default IIS limits further restricted Windows hosting. | Share the 100 MiB file limit, allow 1 MiB request overhead in Kestrel/IIS and web.config, and configure the multipart part limit. Test boundary file validation and configured server limits. |
| High | Private endpoint infrastructure had no App Service VNet integration or tenant setting; storage still allowed public networking/shared keys and RBAC was resource-group scoped. | Add a separate delegated integration subnet, wire App Service to it, configure .NET 10 and tenant ID, scope new RBAC to the storage account, and disable public networking/shared keys. Regenerate ARM JSON. |
| High | .NET 8 is out of support as of November 10, 2026. | Move the API, test host, container and CI to .NET 10 LTS and update hosting/documentation. See [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). HTTP endpoint contracts and container naming remain unchanged. |
| High | The Dockerfile used .NET 6 SDK/runtime for a .NET 8 project. | Build/publish with .NET 10; run the final image as `app` on port 8080. Add a hosted CI image build/runtime check. |
| High | NuGet identified vulnerable direct/transitive versions. | Update Microsoft.Identity.Web to 4.16.1, JWT to its required 8.23.0 minimum, and pin patched Bcl.Cryptography and Pkcs packages and the test host’s Xml package; the application uses the patched .NET 10 shared framework for Text.Json and Xml. Current direct/transitive vulnerability scan is clean. The [Identity.Web advisory](https://github.com/advisories/GHSA-699m-v2jh-245p) explicitly excludes API-only flows; that upgrade is dependency maintenance, not a claim of exploitability here. |
| High | CodeQL alerts #45, #46 and #47 report missing clickjacking protection in web.config and its generated copies. | Add `X-Frame-Options: DENY` to IIS configuration and `Content-Security-Policy: frame-ancestors 'none'` before the ASP.NET pipeline handles Swagger, redirects or authentication. Test framing protection on Swagger, 401 and 404 responses; verify the published IIS config retains the header. |
| Medium | Downloads buffered entire blobs in memory and an existence check raced with deletion, potentially returning 500 instead of 404. | Return the SDK response stream and translate Azure 404s directly. Test stream identity, 404 and other storage errors. |
| Medium | Storage exception messages were exposed in HTTP 500 responses. | Retain detailed server logging and return generic error bodies. Add a disclosure regression test. |
| Medium | Setup and infrastructure docs described removed client-secret/Key Vault/Azurite flows, automatic Entra registration, and CI checks that were not implemented. A standalone Bicep sample contained invalid trailing text. | Replace stale instructions, remove the broken redundant template, identify the canonical deployment path, and document application publication separately from infrastructure. Make infrastructure lint failures fail CI. |

## Project site

`docs/` contains a dependency-free responsive project site with quickstart commands, API examples, response codes, architecture and deployment guidance. `.github/workflows/pages.yml` publishes the static directory through GitHub Pages. The site does not host the .NET backend or request credentials from visitors.

## Validation and remaining boundaries

- 35 unit/HTTP integration tests pass locally on .NET 10, compared with 14 at baseline.
- Solution formatting, Release publishing, Bicep compilation/lint, generated ARM structure checks, and direct/transitive NuGet vulnerability checks are run for this change.
- Browser checks at 1440, 768, 390 and 320 pixels verify no horizontal page overflow, internal links, endpoint disclosures, clipboard copying, and no browser errors.
- GitHub CI checks Linux/Windows unit tests, Linux HTTP tests, infrastructure compilation/lint and container build/runtime configuration. See the PR checks for hosted results.
- No live Azure resource deployment, Entra login flow, managed-identity/RBAC/DNS connectivity, real storage transfer, production load test, IIS host test or live maximum-size transfer was performed. SDK mocks and configuration assertions do not establish those runtime results. The local Docker daemon is unavailable; the hosted image job verifies the container build.
- Existing deployments need operational review: disabling public network/shared-key access affects direct clients. Account-scoping the new role assignment does not remove a previously deployed resource-group role assignment; remove that old assignment explicitly after validating the new access path.
- Container naming remains `<lowercase-oid>-container` for compatibility. The API must remain single-tenant. Extension checks do not inspect file contents or provide malware scanning. Streaming errors after HTTP headers are sent cannot be converted to a JSON error; clients must handle incomplete downloads.
