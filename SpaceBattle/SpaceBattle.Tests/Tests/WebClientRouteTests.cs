using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SpaceBattle.Tests;

public class WebClientRouteTests
{
    [Fact]
    public async Task Game_Client_Serves_Its_Own_Page_And_Assets()
    {
        var snapshot = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            await using var factory = new ServerHostTests.ConfiguredFactory(snapshot);
            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

            using var redirect = await client.GetAsync("/play");
            Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
            Assert.Equal("/play/", redirect.Headers.Location?.OriginalString);

            using var page = await client.GetAsync("/play/");
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
            Assert.Contains("frame-ancestors 'none'", Assert.Single(page.Headers.GetValues("Content-Security-Policy")));
            Assert.Contains("battle-map", await page.Content.ReadAsStringAsync());

            using var script = await client.GetAsync("/play/shell.mjs");
            Assert.Equal(HttpStatusCode.OK, script.StatusCode);
            Assert.Equal("text/javascript", script.Content.Headers.ContentType?.MediaType);
            using var style = await client.GetAsync("/play/theme.css");
            Assert.Equal("text/css", style.Content.Headers.ContentType?.MediaType);

            using var icons = await client.GetAsync("/play/radar-icons.json");
            Assert.Equal(HttpStatusCode.OK, icons.StatusCode);
            Assert.Equal("application/json", icons.Content.Headers.ContentType?.MediaType);
            using var png = await client.GetAsync("/play/missing.png");
            Assert.Equal(HttpStatusCode.NotFound, png.StatusCode);
            using var webp = await client.GetAsync("/play/missing.webp");
            Assert.Equal(HttpStatusCode.NotFound, webp.StatusCode);

            using var missing = await client.GetAsync("/play/missing.mjs");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            using var forbidden = await client.GetAsync("/play/index.html");
            Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        }
        finally { File.Delete(snapshot); }
    }
}
