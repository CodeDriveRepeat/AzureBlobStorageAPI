using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using NetCoreAzureBlobServiceAPI.Interfaces;
using NetCoreAzureBlobServiceAPI.Exceptions;

namespace NetCoreAzureBlobServiceAPI.Services
{
    public class BlobStorageRepository(BlobServiceClient blobServiceClient, ILogger<BlobStorageRepository> logger) : IBlobStorageRepository
    {
        private readonly BlobServiceClient _blobServiceClient = blobServiceClient;
        private readonly ILogger<BlobStorageRepository> _logger = logger;

        public async Task<Stream> DownloadBlobAsync(string containerName, string blobName)
        {
            // Sanitize blobName for logging to prevent log forging (e.g., newline injection)
            var safeBlobName = blobName
                .Replace("\r", string.Empty)
                .Replace("\n", string.Empty);

            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
                var blobClient = containerClient.GetBlobClient(blobName);

                _logger.LogDebug("Downloading blob {BlobName} from container {ContainerName}", safeBlobName, containerName);

                var download = await blobClient.DownloadStreamingAsync();
                return download.Value.Content;
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                throw new BlobNotFoundException(blobName, containerName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error downloading blob {BlobName} from container {ContainerName}", safeBlobName, containerName);
                throw new BlobStorageException($"Failed to download blob '{blobName}' from container '{containerName}'.", ex);
            }
        }

        public async Task<string> UploadBlobAsync(IFormFile file, string containerName, string blobName)
        {
            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
                await containerClient.CreateIfNotExistsAsync();

                var blobClient = containerClient.GetBlobClient(blobName);

                _logger.LogDebug("Uploading blob {BlobName} to container {ContainerName}", blobName, containerName);

                using var stream = file.OpenReadStream();
                await blobClient.UploadAsync(stream, true);

                _logger.LogDebug("Blob uploaded to {BlobUri}", blobClient.Uri);
                return blobClient.Uri.ToString();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading blob {BlobName} to container {ContainerName}", blobName, containerName);
                throw new BlobStorageException($"Failed to upload blob '{blobName}' to container '{containerName}'.", ex);
            }
        }

        public async Task<IEnumerable<Models.BlobInfo>> ListBlobsAsync(string containerName)
        {
            try
            {
                var containerClient = _blobServiceClient.GetBlobContainerClient(containerName);
                var blobs = new List<Models.BlobInfo>();

                // Check if container exists
                if (!await containerClient.ExistsAsync())
                {
                    _logger.LogInformation("Container {ContainerName} does not exist, returning empty list", containerName);
                    return blobs;
                }

                _logger.LogDebug("Listing blobs in container {ContainerName}", containerName);

                await foreach (BlobItem blobItem in containerClient.GetBlobsAsync())
                {
                    var blobClient = containerClient.GetBlobClient(blobItem.Name);
                    blobs.Add(new Models.BlobInfo
                    {
                        Name = blobItem.Name,
                        Url = blobClient.Uri.ToString()
                    });
                }

                _logger.LogDebug("Found {BlobCount} blobs in container {ContainerName}", blobs.Count, containerName);
                return blobs;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing blobs in container {ContainerName}", containerName);
                throw new BlobStorageException($"Failed to list blobs in container '{containerName}'.", ex);
            }
        }
    }
}