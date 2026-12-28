using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class LobbyPolicyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Registered_Policy_Controls_Only_Current_Participant_Confirmations(bool majority)
    {
        var services = new ServiceCollection();
        services.AddShared(Mock.Of<IGamePluginCatalog>());
        if (majority)
        {
            var policy = new ThreePlayerMajority();
            services.AddShared<IRuleConfirmationPolicy>(policy);
            services.AddShared<ILobbyRosterCheck>(policy);
        }
        FixtureComposition.Configure(services, new ConfigurationManager());
        using var provider = services.BuildServiceProvider();
        var rooms = provider.GetRequiredService<IGameRuleRooms>();
        if (majority)
            Assert.Throws<ArgumentException>(() => rooms.Create("match", "a", ["a", "b"]));
        rooms.Create("match", "a", ["a", "b", "c"]);
        var room = rooms.Find("match");
        var game = Mock.Of<IManagedGameHost>();
        var launches = 0;
        var binding = Assert.Single(provider.GetServices<IGameStartBinding>());
        binding.Bind((start, player, revision) => start.Start(player, revision, _ =>
        {
            launches++;
            return game;
        }));
        var rules = new GameActionRules(new Dictionary<string, string[]>());
        var first = room.Propose("a", rules);
        room.Confirm("a", first);
        room.Confirm("b", first);
        var current = room.Propose("b", rules);
        Assert.Throws<InvalidOperationException>(() => room.Confirm("a", first));
        Assert.Throws<UnauthorizedAccessException>(() => room.Confirm("other", current));
        room.Confirm("a", current);
        room.Confirm("a", current);
        Assert.Throws<InvalidOperationException>(() => rooms.Start("match", "a", current));
        room.Confirm("b", current);
        if (!majority)
        {
            Assert.Throws<InvalidOperationException>(() => rooms.Start("match", "b", current));
            room.Confirm("c", current);
        }
        Assert.Equal(0, launches);
        rooms.Start("match", "a", current);
        rooms.Start("match", "c", current);
        Assert.Equal(1, launches);
        Assert.Throws<InvalidOperationException>(() => room.Propose("a", rules));
    }

    [Fact]
    public void The_Lobby_Has_No_Http_Dependency_And_Is_Not_In_The_Runtime()
    {
        var lobby = typeof(GameRulesLobby).Assembly;
        var runtime = typeof(IGameRulesRoom).Assembly;
        Assert.NotSame(runtime, lobby);
        Assert.DoesNotContain(runtime.GetReferencedAssemblies(), reference => reference.Name == lobby.GetName().Name);
        Assert.DoesNotContain(lobby.GetReferencedAssemblies(), reference =>
            reference.Name!.Contains("AspNetCore") || reference.Name.StartsWith("SpaceBattle.Http"));
    }
}
