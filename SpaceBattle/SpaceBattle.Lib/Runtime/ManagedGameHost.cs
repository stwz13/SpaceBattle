namespace SpaceBattle.Lib;


/// <summary>A stable address for a game. All queue access is confined to its owning thread.</summary>
public sealed partial class ManagedGameHost : IManagedGameHost, ITransferGuard
{
    private IManagedGame _game;
    private ICommandTarget _thread;
    private IGameRunner _runner;
    private readonly object _gate;
    private readonly Func<IGameRunner, IMessage, ICommand> _post;
    private readonly Func<ICommandTarget, Action, Task> _invoke;
    private readonly Func<IGame, Action<string>, ICommand> _snapshot;
    private readonly Func<IGameRunner, ICommandTarget, Action, Task> _enqueue;
    private readonly Action<IGameRunner> _wake;
    private readonly IGameHostLifecycle _lifecycle;
    private readonly GameHostTransferService _transfer;

    public ManagedGameHost(IManagedGame game, ICommandTarget thread, IGameRunner runner, object gate,
        Func<IGameRunner, IMessage, ICommand> post, Func<ICommandTarget, Action, Task> invoke,
        Func<IGame, Action<string>, ICommand> snapshot, Func<IGameRunner, ICommandTarget, Action, Task> enqueue,
        Action<IGameRunner> wake, IGameHostLifecycle lifecycle)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        _thread = thread ?? throw new ArgumentNullException(nameof(thread));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _post = post ?? throw new ArgumentNullException(nameof(post));
        _invoke = invoke ?? throw new ArgumentNullException(nameof(invoke));
        _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        _enqueue = enqueue ?? throw new ArgumentNullException(nameof(enqueue));
        _enqueue = ObserveEnqueue(_enqueue);
        _wake = wake ?? throw new ArgumentNullException(nameof(wake));
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _transfer = GameHostTransferService.Create(_lifecycle, _gate, PauseAndSnapshot, ResumeBuffered);
        _transfer.Available = () => _game.Admission?.Available ?? int.MaxValue;
    }

    internal IGameActivation Activation { get; set; } = GameActivation.None;
    IGameActivation IManagedGameHost.Activation => Activation;
    public IManagedGame Game => _game;
    public IGameRunner Runner => _runner;
    public string Id => _game.Id;
    public ICommandTarget Thread { get { lock (_gate) return _thread; } }
    public IHostPhase State { get { lock (_gate) return _lifecycle.State; } }

    public void Send(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_gate)
        {
            if (message.GameId != Id) throw new MessageFormatException("The message belongs to another game.");
            if (_transfer.TrySend(message)) return;
            if (!_lifecycle.State.CanExecute) throw new ServerOverloadedException("The game is suspended.");
            var admission = _game.Admission;
            if (admission != null)
            {
                admission.Submit(_runner, owner => _thread.TryAdd(_post(owner, message)));
            }
            else
            if (!_thread.TryAdd(_post(_runner, message)))
                throw new ServerOverloadedException("The game thread is full.");
            IdleGame?.WorkAccepted();
        }
    }

    bool ITransferGuard.Frozen => _transfer.Frozen;

    private void RequireMutable()
    {
        if (_transfer.Frozen) throw new ServerOverloadedException("The transfer has not been resolved.");
    }

    public Task Execute(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_gate)
        {
            RequireMutable();
            var game = _game;
            return _invoke(_thread, () =>
            {
                using var entered = game.Scope.Enter();
                action();
            });
        }
    }

    public Task Enqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_gate)
        {
            if (!_lifecycle.State.CanExecute) throw new InvalidOperationException("The game is not running.");
            var admission = _game.Admission;
            if (admission != null)
            {
                Task completion = Task.CompletedTask;
                admission.Submit(_runner, owner =>
                {
                    completion = _enqueue(owner, _thread, action);
                    return true;
                });
                return completion;
            }
            return _enqueue(_runner, _thread, action);
        }
    }

    public Task Wake()
    {
        lock (_gate)
        {
            RequireMutable();
            if (!_lifecycle.State.HasLocalOwner)
                throw new InvalidOperationException("The game no longer belongs to this host.");
            return RunOnThread(_thread, ActivateCurrentGame);
        }
    }

    private Task RunOnThread(ICommandTarget thread, Action action)
    {
        if (thread.ThreadId != Environment.CurrentManagedThreadId) return _invoke(thread, action);
        action();
        return Task.CompletedTask;
    }

    private void ActivateCurrentGame()
    {
        using var entered = _game.Scope.Enter();
        var wasPaused = _game.Paused;
        _game.Paused = false;
        try
        {
            foreach (var restoration in _game.Pending.OfType<RestoreGameStateCommand>()) restoration.Execute();
            Activation.Activate();
        }
        catch
        {
            _game.Paused = wasPaused;
            throw;
        }
        // The runner also handles a restored queue which was filled before it was created.
        _wake(_runner);
        IdleGame?.WorkAccepted();
        IdleGame?.ObserveQueue();
    }

    public async Task<string> PauseAndSnapshot()
    {
        Task paused;
        string? json = null;
        Task cleanup = Task.CompletedTask;
        lock (_gate)
        {
            if (!_lifecycle.State.CanBeginMove) throw new InvalidOperationException("The game is not running.");
            _lifecycle.BeginMove();
            paused = _invoke(_thread, () =>
            {
                _game.Paused = true;
                using var entered = _game.Scope.Enter();
                cleanup = Activation.SuspendAsync();
                _snapshot(_game, text => json = text).Execute();
            });
        }
        await paused.ConfigureAwait(false);
        await cleanup.ConfigureAwait(false);
        return json!;
    }

    public async Task Resume()
    {
        lock (_gate)
            if (!_lifecycle.State.HasLocalOwner)
                throw new InvalidOperationException("The game no longer belongs to this host.");
        await Wake().ConfigureAwait(false);
        lock (_gate) _lifecycle.Resume();
    }

    public void MarkStopped() { lock (_gate) _lifecycle.Stop(); }
}
