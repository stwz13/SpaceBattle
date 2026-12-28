using App;
using App.Scopes;

using SpaceBattle.Lib;
namespace SpaceBattle.Tests;

/// <summary>The single composition root for a running server. No runtime command resolves these services itself.</summary>
internal static class TestServerComposition
{
    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots = null,
        Action? configureCommands = null, ILog? log = null) => Create(options, snapshots, configureCommands, log, []);

    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots,
        Action? configureCommands, ILog? log, IEnumerable<IServerExtension> modules)
        => Create(options, snapshots, configureCommands, log, modules, GameInputFacade.Default);

    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots,
        Action? configureCommands, ILog? log, IEnumerable<IServerExtension> modules, IGameInputFacade input)
        => Create(options, snapshots, configureCommands, log, modules, input, null);

    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots,
        Action? configureCommands, ILog? log, IEnumerable<IServerExtension> modules, IGameInputFacade input,
        IGameSnapshotFormatWriter? snapshotWriter)
        => Create(options, snapshots, configureCommands, log, modules, input, snapshotWriter, null);

    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots,
        Action? configureCommands, ILog? log, IEnumerable<IServerExtension> modules, IGameInputFacade input,
        IGameSnapshotFormatWriter? snapshotWriter, Func<ServerOptions, IPlayerTokenValidator>? defaultValidator, WorkerFactories? factories = null, Action<WorkerAdministration>? ready = null, WorkerSettings? workers = null)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var fixture = new TopologyFixture(workers ?? new WorkerSettings(), factories, ready);
        return ServerComposition.Create(fixture, options, snapshots, configureCommands, log, [.. modules, fixture],
            input, snapshotWriter, defaultValidator);
    }
}
