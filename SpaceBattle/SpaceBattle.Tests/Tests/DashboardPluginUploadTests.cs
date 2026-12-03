using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class DashboardPluginUploadTests
{
    private const string Key = "operator-test-key";
    private const string Upload = "/dashboard/plugins";
    private const string Dll = "RepairPlugin.dll";

    [Fact]
    public async Task Operator_Can_Stage_An_Assembly_Without_Overwriting_Or_Activating_It()
    {
        var staging = Directory.CreateTempSubdirectory("spacebattle-plugin-test-");
        try
        {
            await using var factory = new ServerHostTests.ConfiguredFactory(Path.Combine(staging.FullName, "snapshot.json"));
            await using var host = Configure(factory, staging.FullName);
            using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var denied = await Post(client, Dll, [0], timeout.Token);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

            client.DefaultRequestHeaders.Authorization = Credentials;
            var status = await client.GetFromJsonAsync<JsonElement>(Upload, timeout.Token);
            var limit = status.GetProperty("maxBytes").GetInt32();
            using var ui = await client.GetAsync("/dashboard/plugin-upload.js", timeout.Token);
            Assert.Equal(HttpStatusCode.OK, ui.StatusCode);
            using var noHeader = await Post(client, Dll, [0], timeout.Token, includeHeader: false);
            Assert.Equal(HttpStatusCode.Forbidden, noHeader.StatusCode);
            using var wrongExtension = await Post(client, "readme.txt", [0], timeout.Token);
            Assert.Equal(HttpStatusCode.BadRequest, wrongExtension.StatusCode);
            using var reserved = await Post(client, "NUL.dll", [0], timeout.Token);
            Assert.Equal(HttpStatusCode.BadRequest, reserved.StatusCode);
            using var wrongType = await Post(client, Dll, [0], timeout.Token, mediaType: "text/plain");
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongType.StatusCode);
            using var oversized = await Post(client, Dll, new byte[limit + 1], timeout.Token);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
            using var oversizedStream = await Post(client, Dll, new byte[limit + 1], timeout.Token, knownLength: false);
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversizedStream.StatusCode);
            using var invalid = await Post(client, Dll, [0], timeout.Token);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Empty(staging.EnumerateFileSystemInfos());

            var assembly = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "TestPlugins", Dll), timeout.Token);
            using var first = await Post(client, Dll, assembly, timeout.Token);
            using var second = await Post(client, Dll, assembly, timeout.Token);
            var firstFile = await StagedFile(first, staging.FullName, timeout.Token);
            var secondFile = await StagedFile(second, staging.FullName, timeout.Token);
            Assert.NotEqual(firstFile, secondFile);
            Assert.Equal(assembly, await File.ReadAllBytesAsync(firstFile, timeout.Token));
            Assert.Equal(assembly, await File.ReadAllBytesAsync(secondFile, timeout.Token));

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p", "demo"));
            var catalogue = await client.GetFromJsonAsync<JsonElement>("/games/demo/plugins", timeout.Token);
            Assert.Empty(catalogue.GetProperty("commands").EnumerateArray());
        }
        finally { staging.Delete(recursive: true); }
    }

    [Fact]
    public async Task An_Operator_Key_Alone_Does_Not_Enable_Uploads()
    {
        await using var factory = new ServerHostTests.ConfiguredFactory(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json"));
        await using var host = Configure(factory, directory: null);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        client.DefaultRequestHeaders.Authorization = Credentials;
        using var response = await client.GetAsync(Upload);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static AuthenticationHeaderValue Credentials => new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"dashboard:{Key}")));

    private static WebApplicationFactory<Program> Configure(WebApplicationFactory<Program> factory, string? directory) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Dashboard:AccessKey"] = Key,
                ["Dashboard:PluginUploadDirectory"] = directory,
                ["Server:SnapshotOnStop"] = "false",
                ["Server:RestoreOnStart"] = "false"
            })));

    private static async Task<HttpResponseMessage> Post(HttpClient client, string name, byte[] bytes, CancellationToken cancellation,
        bool includeHeader = true, string mediaType = "application/octet-stream", bool knownLength = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Upload}/{name}");
        request.Content = knownLength ? new ByteArrayContent(bytes) : new StreamContent(new UnmeasuredStream(bytes));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        if (includeHeader) request.Headers.Add("X-SpaceBattle-Plugin", "1");
        return await client.SendAsync(request, cancellation);
    }

    private static async Task<string> StagedFile(HttpResponseMessage response, string directory, CancellationToken cancellation)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellation);
        var relative = body.GetProperty("file").GetString()!;
        Assert.EndsWith($"/{Dll}", relative);
        return Path.Combine(directory, relative);
    }

    private sealed class UnmeasuredStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
