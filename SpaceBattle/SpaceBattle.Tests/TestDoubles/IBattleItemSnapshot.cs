using SpaceBattle.Lib;

namespace SpaceBattle.Tests.BattleExtensions;

public interface IBattleItemSnapshot
{
    IGameWorld Battle { get; }
    IGameItemStorage Storage { get; }
    string ItemId { get; }
    string BattleId { set; }
    IGameItem SelectedItem { set; }
}
