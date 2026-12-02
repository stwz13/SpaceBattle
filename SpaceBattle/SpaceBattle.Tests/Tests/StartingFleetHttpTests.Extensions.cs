using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 4)]
    public async Task Refuel_Uses_The_Selected_Source_Adapter_Before_And_After_Restore(bool alternate, int amount)
    {
        var path = Path.GetTempFileName();
        try
        {
            var document = JsonNode.Parse(await File.ReadAllTextAsync(StartingFleetCatalog.DefaultPath))!;
            var fighter = document["templates"]!["fighter"]!;
            fighter["properties"]!["ShieldEfficiency"] = new JsonObject { ["type"] = "double", ["value"] = 0.5 };
            fighter["adjustable"]!["ShieldEfficiency"] = new JsonObject { ["max"] = 1 };
            await File.WriteAllTextAsync(path, document.ToJsonString());

            var decimalInput = new Mock<IStartingFleetValueType>();
            decimalInput.SetupGet(type => type.Tag).Returns("double");
            decimalInput.Setup(type => type.Read(It.IsAny<JsonElement>(), It.IsAny<JsonElement>()))
                .Returns((JsonElement value, JsonElement constraint) => value.GetDouble() <= constraint.GetProperty("max").GetDouble()
                    ? value.GetDouble() : throw new ArgumentException("Efficiency exceeds the configured limit."));
            void Register(IServiceCollection services)
            {
                services.AddSingleton(decimalInput.Object);
                if (alternate)
                    services.AddGameRuleAdapter(RegisterIoCDependencyGameRuleAdapter.ForKind<IRefuelSource>(
                        "Tanker", item => new CappedRefuelSource(item)));
            }

            await using var source = new Factory(path, compose: Register);
            using var first = Player(source, "p1");
            using var second = Player(source, "p2");
            await OpenLobby(first);
            string WithEfficiency(double efficiency)
            {
                var proposal = JsonNode.Parse(Proposal)!;
                proposal["parameters"]!["Fleet.Starting"]!["initial"]!["fighter"]!["ShieldEfficiency"] = efficiency;
                return proposal.ToJsonString();
            }

            using var invalidPayload = Json(WithEfficiency(2));
            using var invalid = await first.PutAsync(Rules, invalidPayload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            var revision = await Propose(first, WithEfficiency(0.75));
            await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
            await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
            await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
            var refuel = new
            {
                id = "fleet-1-2", action = "Refuel", roles = new Dictionary<string, string> { ["Target"] = "fleet-1-1" }
            };
            await Send(first, "FleetOrder", refuel);
            await source.Game.Enqueue(() =>
            {
                var ship = Items().Get("fleet-1-1");
                Assert.Equal(0.75, ship.GetProperty("ShieldEfficiency"));
                Assert.Equal(15 + amount, ship.GetProperty("Fuel"));
                var tanker = Items().Get("fleet-1-2");
                Assert.Equal(80 - amount, tanker.GetProperty("FuelReserve"));
                Assert.Equal(alternate, Ioc.Resolve<IRefuelSource>(
                    GeneratedNames.AdapterDependency(typeof(IRefuelSource)), tanker) is CappedRefuelSource);
                ship.SetProperty("RefuelAmount", 12);
                Assert.Equal(12, Ioc.Resolve<IRefuelSource>(GeneratedNames.AdapterDependency(typeof(IRefuelSource)), ship).RefuelAmount);
            }).WaitAsync(Timeout);

            var snapshots = new MemorySnapshotStore(new());
            await source.ServerApplication.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);
            await using var target = new Factory(path, "restore-host", Register);
            using var recovered = Player(target, "p1");
            await target.ServerApplication.Runtime.Restore(snapshots).WaitAsync(Timeout);
            await Send(recovered, "FleetOrder", refuel);
            await target.Game.Enqueue(() =>
            {
                var ship = Items().Get("fleet-1-1");
                Assert.Equal(0.75, ship.GetProperty("ShieldEfficiency"));
                Assert.Equal(15 + 2 * amount, ship.GetProperty("Fuel"));
                Assert.Equal(80 - 2 * amount, Items().Get("fleet-1-2").GetProperty("FuelReserve"));
            }).WaitAsync(Timeout);
        }
        finally { File.Delete(path); }
    }
}
