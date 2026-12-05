namespace SpaceBattle.Lib;

internal sealed class BattleOutcomeRule(IBattleExecutionProgress progress, IBattleShipClassifier ships,
    Action considerDraw, Action finish)
{
    public void Observe(IReadOnlyCollection<IGameItem> items) => progress.Observe(items.Where(ships.IsShip));

    public void Complete(IReadOnlyCollection<IGameItem> items)
    {
        Observe(items);
        if (progress.IsInProgress) considerDraw();
        if (progress.Current.IsFinished) finish();
    }
}
