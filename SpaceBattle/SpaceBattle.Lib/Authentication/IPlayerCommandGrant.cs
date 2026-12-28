namespace SpaceBattle.Lib;

/// <summary>Grants the player access to a command before its target access rules are evaluated.</summary>
public interface IPlayerCommandGrant
{
    bool Allows(IAuthenticatedMessage message);
}
