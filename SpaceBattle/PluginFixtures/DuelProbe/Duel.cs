using SpaceBattle.Contracts;

namespace SpaceBattle.PluginFixtures;

public sealed class Duel : IDataGameModule, IMatchRules<Scores, Bid, PersonalScore, Winner>
{
    public void Configure(IDataGameBuilder builder)
    {
        builder.OwnedItem("Seat", "seat1", players => players[0]);
        builder.OwnedItem("Seat", "seat2", players => players[1]);
        var schedules = builder.Require<IMatchSchedules>();
        builder.Require<IMatchRegistration>().Register("duel", "Bid", schedules.Schedule(this, schedules.Turns));
    }

    public Scores Create(IReadOnlyList<string> players) => players.Count == 2
        ? new Scores(players.ToDictionary(p => p, _ => 0))
        : throw new ArgumentException("Expected two players.");

    public void Apply(Scores state, string player, Bid move)
    {
        state.Points[player] += move.Amount;
        if (move.Amount is < 1 or > 2) throw new ArgumentException("Invalid bid.");
    }

    public PersonalScore View(Scores state, string player) => new(state.Points[player]);

    public Winner? Result(Scores state) =>
        state.Points.Where(p => p.Value >= 2).Select(p => new Winner(p.Key)).SingleOrDefault();
}
