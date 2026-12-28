using App;
using App.Scopes;

namespace SpaceBattle.Lib;

/// <summary>The single composition root for a running server. No runtime command resolves these services itself.</summary>
public static class ServerComposition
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
        IGameSnapshotFormatWriter? snapshotWriter, Func<ServerOptions, IPlayerTokenValidator>? defaultValidator)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(input);
        var extensions = new ServerExtensionRegistration();
        foreach (var module in modules) module.Configure(extensions);
        options = new ServerOptionsBuilder(options).Configure(extensions.ApplyOptions).Build();
        var admission = extensions.Admission;
        new InitCommand().Execute();
        var previous = Ioc.Resolve<object>("IoC.Scope.Current");
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        try
        {
            var output = log ?? new MemoryLog(new System.Collections.Concurrent.ConcurrentQueue<(string, Exception, ErrorAction, int)>());
            new RegisterIoCDependencyServerFoundation(options.Threads, options.Queues, options.Placement, options.Scheduling) { Extensions = extensions }.Execute();
            new RegisterIoCDependencyServerRuntime(options.World, options.Queues, options.Placement, admission)
            {
                OwnsTopology = extensions.Workers is null,
                Input = input,
                SnapshotWriter = snapshotWriter,
                CommandSnapshotCodecFactory = extensions.CommandSnapshotCodecFactory
            }.Execute();
            IoCRegistrar.Register(ErrorDependencies.NamedActions, args => args.Length == 0
                ? extensions.NamedActions : throw new ArgumentException("Named error actions take no arguments."));
            new RegisterIoCDependencyServerSecurity(options.Authorization)
            {
                Validator = extensions.TokenValidator ?? defaultValidator?.Invoke(options)
            }.Execute();
            configureCommands?.Invoke();
            extensions.Install(output);
            new RegisterIoCDependencyServerPolicies(options.Authorization, output, extensions.Recovery).Execute();
            var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
            var runtime = Ioc.Resolve<GameRuntime>(RuntimeDependencies.Games);
            var validator = Ioc.Resolve<IPlayerTokenValidator>(AuthenticationDependencies.Validator);
            var parser = Ioc.Resolve<IMessageParser>(MessageDependencies.Parser);
            var whitelist = Ioc.Resolve<ICommandWhitelist>(MessagePipelineDependencies.Whitelist);
            IMessage Authenticate(IMessage message, PlayerIdentity identity) => ScopeExecution.InScope(scope,
                () => Ioc.Resolve<IMessage>(AuthenticationDependencies.Authenticate, message, identity));
            return new ServerApplication(runtime, validator,
                player => extensions.Receiver(new AuthenticatedReceiverContext(player,
                    authenticate => new AuthenticatedMessageReceiver(parser, runtime, whitelist, player, authenticate), Authenticate)),
                snapshots ?? new FileSnapshotStore(options.Snapshots.SnapshotPath, new object()), options, new object())
            { GameIds = admission };
        }
        finally { Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", previous).Execute(); }
    }
}
