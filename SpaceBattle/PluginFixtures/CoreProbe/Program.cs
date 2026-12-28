using SpaceBattle.Lib;

var startup = System.Diagnostics.Stopwatch.StartNew();
var limit = TimeSpan.FromSeconds(15);
var snapshots = new MemorySnapshotStore(new());
await Run(restore: false);
await Run(restore: true);
Console.WriteLine("Core command, tick, restore and stop passed.");

async Task Run(bool restore)
{
    var options = new BattleOptions
    {
        World = { Games = restore ? [] : ["probe"], ItemKinds = new() { ["Meter"] = ["Reading"] } },
        Snapshots = { RestoreOnStart = restore, SnapshotOnStop = true }
    };
    await using var workers = new Platform.Runtime.WorkerHost(1, 64, 16);
    var app = BattleComposition.Create(new SharedWorkerExtension(workers), options, snapshots, new RegisterIoCDependencyMacroCommand().Execute, null, [new LocalOnly()], GameInputFacade.Default, null, null);
    await app.Start().WaitAsync(limit);
    if (!restore)
    {
        Console.WriteLine($"startup_ms={startup.Elapsed.TotalMilliseconds:F3}");
        QueueBaseline.Measure();
    }
    try
    {
        var host = app.Runtime.Games.Single();
        await host.Enqueue(() =>
        {
            if (!restore)
                Require<IItemCreator>(ItemDependencies.Creator).Create("Meter", "sensor", [new("Reading", 41)]);
            var item = Require<IGameItemStorage>(GameItemStorageDependencies.Storage).Get("sensor");
            if (!Equals(item.GetProperty("Reading"), restore ? 42 : 41))
                throw new InvalidDataException("Unexpected reading.");
            new CallbackCommand(() => item.SetProperty("Reading", (int)item.GetProperty("Reading") + 1)).Execute();
            Require<ICommand>(GameTickDependencies.Step).Execute();
            if (!Equals(item.GetProperty("Reading"), restore ? 43 : 42))
                throw new InvalidDataException("Command effect lost after tick.");
        }).WaitAsync(limit);
    }
    finally { await app.Stop().WaitAsync(limit); }
    if (app.Runtime.Server.IsRunning) throw new InvalidOperationException("Server still running.");
}

static T Require<T>(string key) where T : class =>
    ScopeExecution.TryResolve<T>(key, out var value) ? value : throw new InvalidOperationException(key);

sealed class LocalOnly : IBattleExtension, IPlayerTokenValidator
{
    public void Configure(BattleExtensionRegistration registration) => registration.UseTokenValidator(this);
    public Task<PlayerIdentity> Validate(string token) => Task.FromException<PlayerIdentity>(new UnauthorizedAccessException());
}
