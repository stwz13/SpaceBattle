using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SpaceBattle.Tests;

public class WebClientRouteTests
{
    [Fact]
    public async Task Game_Client_Serves_Only_The_Bot_Arena_And_Its_Assets()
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
            var html = await page.Content.ReadAsStringAsync();
            Assert.Contains("Арена ботов", html);
            Assert.Contains("id=\"bot-run\"", html);
            Assert.Contains("id=\"sign-in\"", html);
            Assert.Contains("id=\"battle-map\"", html);
            Assert.Contains("./radar.mjs", html);
            Assert.DoesNotContain("data-tab=", html);
            Assert.DoesNotContain("replay-", html);
            Assert.DoesNotContain("training-", html);

            using var script = await client.GetAsync("/play/shell.mjs");
            Assert.Equal(HttpStatusCode.OK, script.StatusCode);
            Assert.Equal("text/javascript", script.Content.Headers.ContentType?.MediaType);
            using var style = await client.GetAsync("/play/theme.css");
            Assert.Equal("text/css", style.Content.Headers.ContentType?.MediaType);
            using var arena = await client.GetAsync("/play/bot-arena.css");
            Assert.Equal(HttpStatusCode.OK, arena.StatusCode);
            Assert.Equal("text/css", arena.Content.Headers.ContentType?.MediaType);
            using var radar = await client.GetAsync("/play/radar.mjs");
            Assert.Equal(HttpStatusCode.OK, radar.StatusCode);
            Assert.Equal("text/javascript", radar.Content.Headers.ContentType?.MediaType);

            foreach (var asset in new[] { "training.mjs", "training-field.mjs", "replays.mjs", "orders.mjs", "pilot-panel.mjs", "bot-arena.html" })
            {
                using var retired = await client.GetAsync("/play/" + asset);
                Assert.Equal(HttpStatusCode.NotFound, retired.StatusCode);
            }

            using var missing = await client.GetAsync("/play/missing.mjs");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            using var forbidden = await client.GetAsync("/play/index.html");
            Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        }
        finally { File.Delete(snapshot); }
    }
}
