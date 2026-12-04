using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Fact]
    public async Task A_Registered_Planner_Can_Replace_The_File_Based_Fleet()
    {
        var planner = new Mock<IStartingFleetPlanner>(MockBehavior.Strict);
        planner.Setup(value => value.Validate(It.Is<JsonElement>(input => input.ValueKind == JsonValueKind.True)));
        planner.Setup(value => value.ValidateRoster(It.IsAny<JsonElement>(), It.IsAny<IReadOnlyList<string>>()));
        planner.Setup(value => value.Schemas(It.IsAny<JsonElement>()))
            .Returns(new[] { KeyValuePair.Create<string, IEnumerable<string>>("Ship", ["Owner", "Fuel"]) });
        planner.Setup(value => value.Build(It.Is<JsonElement>(input => input.ValueKind == JsonValueKind.True),
                It.Is<IReadOnlyList<string>>(participants => participants.SequenceEqual(new[] { "p1", "p2" })), It.IsAny<IValueCodec>()))
            .Returns(new[]
            {
                new StartingFleetItem("Ship", "first", new Dictionary<string, object> { ["Owner"] = "p1", ["Fuel"] = 31 }),
                new StartingFleetItem("Ship", "second", new Dictionary<string, object> { ["Owner"] = "p2", ["Fuel"] = 29 })
            });
        await using var host = new Factory(catalog: Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json"),
            compose: services => services.AddShared(planner.Object));
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");

        await OpenLobby(first);
        var revision = await Propose(first, """{"parameters":{"Fleet.Starting":true}}""");
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);

        await host.Game.Enqueue(() =>
        {
            Assert.Equal(31, Items().Get("first").GetProperty("Fuel"));
            Assert.Equal(29, Items().Get("second").GetProperty("Fuel"));
        }).WaitAsync(Timeout);
    }
}
