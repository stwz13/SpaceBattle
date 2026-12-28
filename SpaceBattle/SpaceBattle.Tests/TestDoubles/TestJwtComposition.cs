using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal static class TestJwtComposition
{
    public static ServerApplication Create(ServerOptions options, ISnapshotStore? snapshots = null,
        Action? configureCommands = null, ILog? log = null, IEnumerable<IServerExtension>? modules = null,
        IGameInputFacade? input = null, IGameSnapshotFormatWriter? snapshotWriter = null, WorkerFactories? factories = null, Action<WorkerAdministration>? ready = null, WorkerSettings? workers = null) =>
        TestServerComposition.Create(options, snapshots, configureCommands, log, modules ?? [],
            input ?? GameInputFacade.Default, snapshotWriter, settings => JwtServerComposition.CreateValidator(new JwtValidatorFactory(), settings), factories, ready, workers);
}
