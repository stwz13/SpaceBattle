namespace SpaceBattle.Lib;

public sealed partial class ServerOptions
{
    internal ServerOptions Copy() => new()
    {
        ThreadCount = ThreadCount,
        InboxCapacity = InboxCapacity,
        PriorityQueues = PriorityQueues,
        QuantumMilliseconds = QuantumMilliseconds,
        RingReplicas = RingReplicas,
        LoadTolerance = LoadTolerance,
        LoadProbes = LoadProbes,
        AllowedCommands = AllowedCommands.ToArray(),
        CommandTargets = CommandTargets.ToDictionary(x => x.Key, x => x.Value, CommandTargets.Comparer),
        Players = Players.ToDictionary(x => x.Key, x => new PlayerAccessOptions { Commands = x.Value.Commands.ToArray(), Items = x.Value.Items.ToArray() }, Players.Comparer),
        CommandAccessRules = CommandAccessRules.ToDictionary(x => x.Key, x => x.Value.ToArray(), CommandAccessRules.Comparer),
        SnapshotOnStop = SnapshotOnStop,
        RestoreOnStart = RestoreOnStart,
        SnapshotPath = SnapshotPath,
        Games = Games.ToArray(),
        ItemKinds = ItemKinds.ToDictionary(x => x.Key, x => x.Value.ToArray(), ItemKinds.Comparer),
        ItemKindDefinitionsPath = ItemKindDefinitionsPath,
        OptionalItemProperties = OptionalItemProperties.ToDictionary(x => x.Key, x => x.Value.ToArray(), OptionalItemProperties.Comparer),
        ModuleSettings = ModuleSettings,
        JwtIssuer = JwtIssuer,
        JwtAudience = JwtAudience,
        JwtSecret = JwtSecret
    };
}
