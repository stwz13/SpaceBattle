using ICommand = Platform.Runtime.ICommand;
using System.Collections.Concurrent;
using System.Text.Json;
using App;

namespace SpaceBattle.Lib;

/// <summary>Registers managed games in a child scope, preserving the original registrations.</summary>
public sealed class RegisterIoCDependencyManagedGames : ICommand
{
    internal IGameIdAdmission? Admission { get; init; }
    public Func<IManagedGameHost, IGameActivation> ActivationFactory { get; init; } = _ => GameActivation.None;
    public TimeProvider IdleClock { get; init; } = TimeProvider.System;
    public Func<string, string?> ReadIdleEnvironment { get; init; } = Environment.GetEnvironmentVariable;

    public void Execute()
    {
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        var server = Ioc.Resolve<IExecutionRuntime>(ServerDependencies.Instance);
        new RegisterIoCDependencyGameTicks().Execute();
        RegisterIoCDependencyGamePlugins.RegisterStateRestore();
        var rebalanceRouting = new RebalanceRouting();
        IoCRegistrar.Register(RuntimeServiceDependencies.RebalanceRoute, _ => rebalanceRouting);
        IMessageInterpreter interpreter = new IoCMessageInterpreter(ScopedCommandFactory.Message);
        IoCRegistrar.Register(RuntimeServiceDependencies.ActivateGame, _ => ActivationFactory);
        IoCRegistrar.Register(MessagePipelineDependencies.Interpreter, _ => interpreter);
        IoCRegistrar.Register(MessagePipelineDependencies.Decorate, args => args is [Func<IMessageInterpreter, IMessageInterpreter> decorate]
            ? interpreter = decorate(interpreter) : throw new ArgumentException("Expected an interpreter decorator."));
        IoCRegistrar.Register(GameDependencies.Create, args => args is [string id] ? Create(id) : throw new ArgumentException("Expected a game id."));
        var registry = new ManagedGameRegistry(new ConcurrentDictionary<string, IGameHost>());
        var lifecycle = new SemaphoreSlim(1, 1);
        var idle = GameIdlePolicy.Configure(ReadIdleEnvironment, IdleClock, registry, server, lifecycle);
        if (idle != null) registry.OnActivated = idle.Watch;
        Func<string, IManagedGame> create =
            id => ScopeExecution.InScope(scope, () => Ioc.Resolve<IManagedGame>(GameDependencies.Create, id));
        Func<string, IManagedGame> restore = json => ScopeExecution.InScope(scope, () => Ioc.Resolve<IManagedGame>(SerializationDependencies.Restore, json));
        Func<IManagedGame, ICommandTarget?, IManagedGameHost> hostFactory = (game, target) => ScopeExecution.InScope(scope, () =>
            {
                if (Admission?.Denial(game.Id) is { } reason) throw new InvalidOperationException(reason);
                var thread = target ?? Ioc.Resolve<ICommandTarget>(RoutingDependencies.Thread, game.Id);
                var idleGame = idle?.Observe(game);
                var runner = Ioc.Resolve<IGameRunner>(GameDependencies.Runner, (IGame?)idleGame ?? game, thread, (Func<bool>)(() => !game.Paused));
                var gate = new object();
                var hostState = new GameHostLifecycle(gate);
                var host = new ManagedGameHost(game, thread, runner, gate,
                    (owner, message) => new PostToGameCommand(owner, new InterpretMessageCommand(
                        ScopeExecution.InScope(scope, () => Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Interpreter)), Normalize(message))),
                    Invoke, (value, sink) => Ioc.Resolve<global::Platform.Runtime.ICommand>(SerializationDependencies.Snapshot, value, sink),
                    (owner, targetThread, action) =>
                    {
                        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        targetThread.Add(new PostToGameCommand(owner, new CompletionCommand(action, completion)));
                        return completion.Task;
                    }, owner => owner.Wake(), hostState);
                host.IdleGame = idleGame;
                using (game.Scope.Enter())
                {
                    var activation = Ioc.Resolve<Func<IManagedGameHost, IGameActivation>>(RuntimeServiceDependencies.ActivateGame)(host);
                    var mechanics = RegisterIoCDependencyGamePlugins.Current;
                    mechanics.Host = host;
                    var ticks = mechanics.RunsTick ? Ioc.Resolve<LongOperationCommands>(GameTickDependencies.Create,
                        new CommandReceiver(command =>
                        {
                            if (!host.Thread.IsStopping)
                                host.Runner.Post(new TransientGameCommand(command));
                        })) : null;
                    if (ticks is not null) mechanics.StopTick = ticks.Stop.Execute;
                    host.Activation = new GameActivation(() =>
                    {
                        if (ticks is null || mechanics.CanRunTick()) mechanics.ActivateMechanics();
                        try
                        {
                            activation.Activate();
                            if (ticks is not null && mechanics.CanRunTick()) ticks.Start.Execute();
                        }
                        catch (Exception activationError)
                        {
                            try { mechanics.SuspendMechanics(); }
                            catch (Exception cleanupError)
                            {
                                throw new AggregateException("Game startup and mechanic suspension failed.", activationError, cleanupError);
                            }
                            throw;
                        }
                    }, () =>
                    {
                        Task cleanup;
                        try
                        {
                            ticks?.Stop.Execute();
                            cleanup = activation.SuspendAsync();
                        }
                        finally { mechanics.SuspendMechanics(); }
                        return Task.WhenAll(cleanup, mechanics.SuspensionCleanup);
                    });
                }
                return host;
            });
        var games = new GameLifecycle(server, registry, lifecycle, create, hostFactory);
        var snapshots = new GameSnapshotService(server, registry, lifecycle, restore, games);
        if (Admission is { } admission) snapshots.SelectGameIds = ids => ids.Where(id => admission.Denial(id) is null);
        var runtime = new GameRuntime(server, registry, games, snapshots);
        IoCRegistrar.Register(RuntimeServiceDependencies.Registry, _ => registry);
        IoCRegistrar.Register(RuntimeServiceDependencies.Lifecycle, _ => lifecycle);
        IoCRegistrar.Register(RuntimeServiceDependencies.Restore, _ => restore);
        IoCRegistrar.Register(RuntimeServiceDependencies.HostFactory, _ => hostFactory);
        Ioc.Resolve<Action<IMessageInterpreter>>(SerializationDependencies.BindMessageInterpreter)(
            new DelegatingMessageInterpreter(
                () => ScopeExecution.InScope(scope, () => Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Interpreter))));
        IoCRegistrar.Register(RuntimeDependencies.Games, _ => runtime);
        IoCRegistrar.Register(GameDependencies.Registry, _ => runtime);
        IoCRegistrar.Register(GameDependencies.Start, args =>
        {
            if (args is [string id]) return runtime.Start(id);
            return args is [IManagedGame game] ? runtime.Start(game)
                : throw new ArgumentException("Expected an id or a managed game.");
        });
        IoCRegistrar.Register(RuntimeDependencies.StartRestored, args => args is [IManagedGame game] ? runtime.Start(game)
            : throw new ArgumentException("Expected a restored managed game."));
        IoCRegistrar.Register(MessageDependencies.Receiver, _ => new MessageReceiver(Ioc.Resolve<IMessageParser>(MessageDependencies.Parser), runtime));
        IoCRegistrar.Register(RuntimeDependencies.SnapshotAndStop, args => args is [ISnapshotStore store] ? runtime.SnapshotAndStop(store)
            : throw new ArgumentException("Expected a snapshot store."));
        IoCRegistrar.Register(RuntimeDependencies.Restore, args => args is [ISnapshotStore store] ? runtime.Restore(store)
            : throw new ArgumentException("Expected a snapshot store."));
        IoCRegistrar.Register(RuntimeDependencies.MemorySnapshots, _ => new MemorySnapshotStore(new ConcurrentDictionary<string, string>()));
        IoCRegistrar.Register(RuntimeDependencies.SnapshotAndStopCommand, args => args is [ISnapshotStore store]
            ? new SnapshotAndStopCommand(runtime, store) : throw new ArgumentException("Expected a snapshot store."));
    }

    private static ManagedGame Create(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var context = RegisterIoCDependencyGameWorldFactory.Create(id);
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create"));
        IGameScope executionScope;
        using (scope.Enter())
        {
            var insertions = new ItemInsertionUndoBinding();
            var storage = new TransactionalGameItemStorage(context.Storage, insertions.Resolve);
            new RegisterIoCDependencyGameWorld(new GameWorld(context.Id, storage)).Execute();
            IoCRegistrar.Register(TransactionScopeBindings.ItemInsertionUndo, _ => insertions);
            IoCRegistrar.Register(TransactionScopeBindings.Undo, _ => (Func<ITransactionUndo?>)(() => null));
            RegisterIoCDependencyKindAdapters.InstallInGame();
            RegisterIoCDependencyGameSnapshotExtension.InitializeWriters();
            executionScope = RegisterIoCDependencyGamePlugins.Enable(scope, id);
        }
        var state = new GameExecutionState();
        return new ManagedGame(new Game(id, Ioc.Resolve<IGameQueue>(GameDependencies.Queue), executionScope,
            Ioc.Resolve<IQuantum>(GameDependencies.Quantum), () => !state.Paused), executionScope, state);
    }

    internal static Task Invoke(ICommandTarget thread, Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        thread.Add(new CompletionCommand(action, completion));
        return completion.Task;
    }

    private static IMessage Normalize(IMessage message) => message.Args.ValueKind == JsonValueKind.Undefined
        ? new Message(message.GameId, message.Command, JsonSerializer.SerializeToElement<object?>(null)) : message;
}
