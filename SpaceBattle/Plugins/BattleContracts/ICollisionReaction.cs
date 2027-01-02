namespace SpaceBattle.Lib;

/// <summary>Prepare one contact command inside the game action. Null requests the participant's default.</summary>
public interface ICollisionReaction
{
    ICommand? Select(IGamePluginServices services, CollisionContext contact);
}
