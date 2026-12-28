using SpaceBattle.Lib;
using SpaceBattle.Modules;

var reader = new GamePackageReader();
var catalog = new SinglePackage(reader.Read("lamp", args.Single()));
var library = new GameRuleLibrary(catalog);
var store = new MemorySnapshotStore(new());
var limit = TimeSpan.FromSeconds(15);
await Run(false);
await Run(true);
Console.WriteLine("Lamp module loaded, toggled and restored without HTTP.");

async Task Run(bool restore)
{
    AgreedGameStarter starter = null!;
    var options = new ServerOptions { Snapshots = { RestoreOnStart = restore, SnapshotOnStop = true } };
    await using var workers = new Platform.Runtime.WorkerHost(1, 64, 16);
    var app = BattleComposition.Create(new SharedWorkerExtension(workers), options, store, () =>
    {
        new RegisterIoCDependencyMacroCommand().Execute();
        new RegisterIoCDependencyActionComposition().Execute();
        starter = GameRulesComposition.CreateStarter(GameRuleParameterCatalog.Empty, library.Prepare);
        RegisterIoCDependencyGamePlugins.RegisterRestore(catalog.Load, library.Prepare);
    }, null, [new LocalOnly()], GameInputFacade.Default, null, null);
    await app.Start().WaitAsync(limit);
    try
    {
        if (!restore) starter.Start(new ConfirmedGame(), "alice", 1);
        await app.Runtime.Games.Single().Enqueue(() =>
        {
            var player = new PlayerIdentity("alice", "probe", false);
            bool Lit() => App.Ioc.Resolve<Func<PlayerIdentity, System.Text.Json.Nodes.JsonObject?>>(
                GameProjections.State.Key)(player)!["lit"]!.GetValue<bool>();
            if (Lit() != restore) throw new InvalidDataException("Incorrect initial state.");
            App.Ioc.Resolve<ICommand>(MessageDependencies.CommandKey("Toggle"), new Toggle()).Execute();
            if (Lit() == restore) throw new InvalidDataException("Command had no effect.");
        }).WaitAsync(limit);
    }
    finally { await app.Stop().WaitAsync(limit); }
}
