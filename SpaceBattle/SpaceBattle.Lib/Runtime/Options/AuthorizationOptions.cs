namespace SpaceBattle.Lib;

public sealed partial record AuthorizationOptions
{
    public string[] AllowedCommands { get; set; } = [];
    public Dictionary<string, string> CommandTargets { get; set; } = [];
    public Dictionary<string, PlayerAccessOptions> Players { get; set; } = [];
    public Dictionary<string, string[]> CommandAccessRules { get; set; } = [];

    internal AuthorizationOptions Copy() => this with
    {
        CommandGrants = CommandGrants.ToArray(),
        AllowedCommands = AllowedCommands.ToArray(),
        CommandTargets = CommandTargets.ToDictionary(x => x.Key, x => x.Value, CommandTargets.Comparer),
        Players = Players.ToDictionary(x => x.Key, x => new PlayerAccessOptions { Commands = x.Value.Commands.ToArray(), Items = x.Value.Items.ToArray() }, Players.Comparer),
        CommandAccessRules = CommandAccessRules.ToDictionary(x => x.Key, x => x.Value.ToArray(), CommandAccessRules.Comparer)
    };
}
