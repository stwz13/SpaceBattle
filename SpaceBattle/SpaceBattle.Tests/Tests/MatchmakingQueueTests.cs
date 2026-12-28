using SpaceBattle.Plugins.PlayerMatchmaking;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class MatchmakingQueueTests
{
    [Fact]
    public void Waiting_Players_Keep_Their_Position_On_Refresh_And_Expire_When_Idle()
    {
        var clock = new ManualClock();
        var queue = new MatchmakingQueue(new FirstWaitingOpponent(), new LobbyIds(), clock);
        Assert.True(queue.Join("first").IsWaiting);
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(queue.Join("first").IsWaiting);
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal("first", queue.Join("second").Match?.OpponentId);
        Assert.True(queue.Join("idle").IsWaiting);
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.False(queue.Status("idle").IsWaiting);
        Assert.True(queue.Join("next").IsWaiting);
    }

    [Fact]
    public void Alternative_Pairing_Strategy_Respects_The_Same_Queue_And_Lobby_Contract()
    {
        var queue = new MatchmakingQueue(new LastWaitingForThird(), new LobbyIds(), TimeProvider.System);
        Assert.True(queue.Join("first").IsWaiting);
        Assert.True(queue.Join("second").IsWaiting);
        Assert.Equal(new MatchAssignment("second:third", "second"), queue.Join("third").Match);
        Assert.Equal(new MatchAssignment("second:third", "third"), queue.Join("second").Match);
        Assert.True(queue.Status("first").IsWaiting);
    }

    [Fact]
    public void Match_Grants_Apply_Only_To_Fleet_Orders_From_Both_Participants_Until_Release()
    {
        var grants = new MatchFleetGrant();
        var registration = new BattleExtensionRegistration();
        grants.Configure(registration);
        grants.Add("duel", "one", "two");

        IAuthenticatedMessage Order(string player, string game = "duel", string command = "FleetOrder") =>
            new AuthenticatedMessage(new Message(game, command, default), player);

        Assert.True(grants.Allows(Order("one")));
        Assert.True(grants.Allows(Order("two")));
        Assert.False(grants.Allows(Order("outsider")));
        Assert.False(grants.Allows(Order("one", "other")));
        Assert.False(grants.Allows(Order("one", command: "CreateItem")));
        registration.NotifyGameReleased("duel");
        Assert.False(grants.Allows(Order("one")));
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _time = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => _time;
        public void Advance(TimeSpan interval) => _time += interval;
    }

    private sealed class LobbyIds : IMatchLobbyFactory
    {
        public string Create(string first, string second) => $"{first}:{second}";
    }

    private sealed class LastWaitingForThird : IPairingStrategy
    {
        public string? SelectOpponent(string player, IReadOnlyList<string> waiting) => waiting.Count < 2 ? null : waiting[^1];
    }
}
