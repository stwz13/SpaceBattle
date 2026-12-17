namespace SpaceBattle.Contracts;

public interface IStepPolicy<in TMove>
{
    GameStep Next(GameStep current, IReadOnlyList<string> players, string player, TMove move);
}
