using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleResultHttpTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Result_Uses_The_Registered_Active_Battle_Reader(bool useArchiveQuery)
    {
        var reader = new Mock<IActiveBattleResultReader>(MockBehavior.Strict);
        var expected = new BattleProgress(true, true, "from-reader");
        reader.Setup(value => value.ReadProgress(It.IsAny<IManagedGameHost>())).ReturnsAsync(expected);
        reader.Setup(value => value.ReadOutcome(It.IsAny<IManagedGameHost>()))
            .ReturnsAsync(new BattleOutcome(true, true, "from-reader"));
        await using var standard = new Factory();
        await using var host = standard.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(reader.Object);
            if (!useArchiveQuery)
                services.RemoveAll<IHttpBattleResultQuery>();
        }));
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);

        Assert.Equal(expected, await Result(first));
        var game = Assert.IsAssignableFrom<IManagedGameHost>(host.Services.GetRequiredService<IServerApplication>().Runtime.Find(GameId));
        reader.Verify(value => value.ReadProgress(game), useArchiveQuery ? Times.Never() : Times.Once());
        reader.Verify(value => value.ReadOutcome(game), useArchiveQuery ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task The_Lobby_And_Rule_Contracts_Are_Resolved_By_The_Http_Host()
    {
        var validation = new Mock<IGameRuleValidation>();
        var installation = new Mock<IGameRuleInstallation>();
        var roomIds = new List<string>();
        await using var standard = new Factory();
        await using var host = standard.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(validation.Object);
            services.AddSingleton(installation.Object);
            services.AddSingleton<Func<string, IEnumerable<string>, IGameRulesRoom>>(provider => (id, participants) =>
            {
                roomIds.Add(id);
                return new GameRulesLobby(id, participants, provider.GetRequiredService<IGameRuleValidation>());
            });
        }));
        using var first = Player(host, "p1");
        using var second = Player(host, "p2");
        await Start(first, second);

        Assert.Equal([GameId], roomIds);
        validation.Verify(value => value.Validate(It.IsAny<IReadOnlyDictionary<string, JsonElement>>()), Times.Once());
        validation.Verify(value => value.ValidateRoster(It.IsAny<IReadOnlyDictionary<string, JsonElement>>(),
            It.Is<IReadOnlyList<string>>(roster => roster.SequenceEqual(new[] { "p1", "p2" }))), Times.Once());
        installation.Verify(value => value.Install(It.IsAny<IReadOnlyDictionary<string, JsonElement>>()), Times.Once());
        installation.Verify(value => value.Initialize(It.IsAny<IReadOnlyDictionary<string, JsonElement>>(),
            It.IsAny<IReadOnlyList<string>>()), Times.Once());
    }

    [Fact]
    public async Task A_Substituted_Battle_Progress_Preserves_Failure_Across_A_Snapshot()
    {
        var failedProgress = new BattleProgress(true, true, null);
        var restoredFailure = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var standard = new Factory();
        await using var source = standard.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>(_ => (_, _) =>
            {
                var progress = new Mock<IBattleExecutionProgress>();
                progress.SetupGet(value => value.Current).Returns(failedProgress);
                progress.SetupGet(value => value.Failed).Returns(true);
                progress.SetupGet(value => value.Outcome).Returns(new BattleOutcome(true, true, null) { Failed = true });
                return progress.Object;
            })));
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await Start(first, second);
        var sourceApp = source.Services.GetRequiredService<IServerApplication>();
        var snapshots = new MemorySnapshotStore(new());
        var saved = await sourceApp.Runtime.SnapshotAndStop(snapshots).WaitAsync(Timeout);
        var node = JsonNode.Parse(saved[GameId]);
        Assert.True(node?["extensions"]?["actionRules"]?["battleProgress"]?["Failed"]?.GetValue<bool>());

        await using var destination = standard.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>(_ => (tracker, failed) =>
            {
                restoredFailure.SetResult(failed);
                return BattleSimulationModule.CreateExecutionProgress(tracker, failed);
            })));
        using var viewer = Player(destination, "p1");
        await destination.Services.GetRequiredService<IServerApplication>().Runtime.Restore(snapshots).WaitAsync(Timeout);
        Assert.True(await restoredFailure.Task.WaitAsync(Timeout));
    }
}
