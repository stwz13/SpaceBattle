namespace SpaceBattle.Lib;

public sealed partial record AuthorizationOptions
{
    public IReadOnlyList<IPlayerCommandGrant> CommandGrants { get; set; } = [];
}
