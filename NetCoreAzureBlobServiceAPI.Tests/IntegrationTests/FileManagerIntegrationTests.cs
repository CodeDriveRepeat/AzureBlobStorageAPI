using Microsoft.AspNetCore.Builder;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using NetCoreAzureBlobServiceAPI.Exceptions;
using NetCoreAzureBlobServiceAPI.Models;
using NetCoreAzureBlobServiceAPI.Services;

namespace NetCoreAzureBlobServiceAPI.Tests.IntegrationTests;

[Trait("Category", "Integration")]
public class FileManagerIntegrationTests : IClassFixture<TestWebApplicationFactory>
{
    private readonly TestWebApplicationFactory _factory;

    public FileManagerIntegrationTests(TestWebApplicationFactory factory) => _factory = factory;

    private HttpClient CreateClient(string? oid = "IntegrationUser", string scope = "Files.Manage", string? audience = null, int validMinutes = 60)
    {
        var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            TestJwtTokenHelper.GenerateToken(oid, audience, scope, validMinutes));
        return client;
    }

    [Theory]
    [InlineData("/swagger/index.html", HttpStatusCode.OK)]
    [InlineData("/api/FileManager/list", HttpStatusCode.Unauthorized)]
    [InlineData("/not-a-route", HttpStatusCode.NotFound)]
    public async Task Responses_DisallowFraming(string path, HttpStatusCode expected)
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync(path);
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("frame-ancestors 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task List_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/FileManager/list")).StatusCode);
    }

    [Theory]
    [InlineData("Files.Manage", "wrong-audience", 60, HttpStatusCode.Unauthorized)]
    [InlineData("Files.Manage", null, -1, HttpStatusCode.Unauthorized)]
    [InlineData("Files.Read", null, 60, HttpStatusCode.Forbidden)]
    [InlineData("Files.Manage.Other", null, 60, HttpStatusCode.Forbidden)]
    public async Task List_RejectsInvalidTokenOrScope(string scope, string? audience, int validMinutes, HttpStatusCode expected)
    {
        using var client = CreateClient(scope: scope, audience: audience, validMinutes: validMinutes);
        Assert.Equal(expected, (await client.GetAsync("/api/FileManager/list")).StatusCode);
    }

    [Theory]
    [InlineData("Files.Manage")]
    [InlineData("Files.Read Files.Manage profile")]
    public async Task List_WithScope_ReturnsOnlyCallersContainer(string scope)
    {
        _factory.BlobRepositoryMock.Setup(x => x.ListBlobsAsync("integrationuser-container"))
            .ReturnsAsync(new[] { new BlobInfo { Name = "a.txt", Url = "https://example.test/a.txt" } });
        using var client = CreateClient(scope: scope);
        var res = await client.GetAsync("/api/FileManager/list");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<List<BlobInfo>>();
        Assert.Equal("a.txt", Assert.Single(body!).Name);
    }

    [Fact]
    public async Task List_MissingOid_ReturnsUnauthorized()
    {
        using var client = CreateClient(oid: null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/FileManager/list")).StatusCode);
    }

    [Fact]
    public async Task List_SecondUser_UsesSeparateContainer()
    {
        _factory.BlobRepositoryMock.Setup(x => x.ListBlobsAsync("seconduser-container")).ReturnsAsync(Array.Empty<BlobInfo>());
        using var client = CreateClient("SecondUser");
        var res = await client.GetAsync("/api/FileManager/list");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Empty((await res.Content.ReadFromJsonAsync<List<BlobInfo>>())!);
    }

    [Fact]
    public async Task Upload_ValidMultipart_ReturnsBlobUri()
    {
        _factory.BlobRepositoryMock.Setup(x => x.UploadBlobAsync(It.IsAny<IFormFile>(), "integrationuser-container", It.IsAny<string>()))
            .ReturnsAsync("https://example.test/blob.txt");
        using var client = CreateClient();
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent("hello"), "file", "sample.txt");
        var res = await client.PostAsync("/api/FileManager/upload", content);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("https://example.test/blob.txt", await res.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("bad.exe", "content")]
    [InlineData("empty.txt", "")]
    public async Task Upload_InvalidFile_ReturnsBadRequest(string name, string value)
    {
        using var client = CreateClient();
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(value), "file", name);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/FileManager/upload", content)).StatusCode);
    }

    [Fact]
    public void UploadLimits_AllowMultipartOverhead()
    {
        var forms = _factory.Services.GetRequiredService<IOptions<FormOptions>>().Value;
        var kestrel = _factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;
        Assert.Equal(FileManagementService.MaxFileSizeBytes, forms.MultipartBodyLengthLimit);
        Assert.True(kestrel.Limits.MaxRequestBodySize > forms.MultipartBodyLengthLimit);
        var iis = _factory.Services.GetRequiredService<IOptions<IISServerOptions>>().Value;
        Assert.Equal(kestrel.Limits.MaxRequestBodySize, iis.MaxRequestBodySize);
    }

    [Fact]
    public async Task Download_ReturnsContentAndAttachment()
    {
        _factory.BlobRepositoryMock.Setup(x => x.DownloadBlobAsync("integrationuser-container", "file.txt"))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes("downloaded content")));
        using var client = CreateClient();
        var res = await client.GetAsync("/api/FileManager/download?blobName=file.txt");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("downloaded content", await res.Content.ReadAsStringAsync());
        Assert.Equal("attachment", res.Content.Headers.ContentDisposition?.DispositionType);
    }

    [Fact]
    public async Task Download_MissingBlob_ReturnsNotFound()
    {
        _factory.BlobRepositoryMock.Setup(x => x.DownloadBlobAsync("integrationuser-container", "missing.txt"))
            .ThrowsAsync(new BlobNotFoundException("missing.txt", "integrationuser-container"));
        using var client = CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/FileManager/download?blobName=missing.txt")).StatusCode);
    }

    [Fact]
    public async Task List_StorageFailure_DoesNotDiscloseDetails()
    {
        _factory.BlobRepositoryMock.Setup(x => x.ListBlobsAsync("erroruser-container"))
            .ThrowsAsync(new BlobStorageException("private storage account details"));
        using var client = CreateClient("ErrorUser");
        var res = await client.GetAsync("/api/FileManager/list");
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.DoesNotContain("private storage", await res.Content.ReadAsStringAsync());
    }
}
