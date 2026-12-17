namespace SpaceBattle.Lib;

public sealed class AuthorizationOptions
{
    public string[] AllowedCommands { get; set; } = [];
    public Dictionary<string, string> CommandTargets { get; set; } = [];
    public Dictionary<string, PlayerAccessOptions> Players { get; set; } = [];
    public Dictionary<string, string[]> CommandAccessRules { get; set; } = [];
}
