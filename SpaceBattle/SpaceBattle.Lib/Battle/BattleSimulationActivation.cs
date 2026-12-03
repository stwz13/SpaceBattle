namespace SpaceBattle.Lib;

internal sealed class BattleSimulationActivation(IBattleExecutionProgress progress, IBattleExecutionPolicy execution,
    NamedErrorActions namedActions, IErrorRecovery recovery)
{
    private Action _stop = () => { };
    private Action _report = () => { };
    private Action<Action> _recoverMovement = recovery.Execute;

    public void RecoverMovement(Action execute) => _recoverMovement(execute);

    public void StopAndReport()
    {
        _stop();
        _report();
    }

    public GameActivation Create(IManagedGameHost host, BattleTickRules tickRules,
        IEnumerable<IBattleTickRuleLifecycle> lifecycles, Action stopMovement,
        Func<ICommandReceiver, LongOperationCommands> createTicks)
    {
        var owner = host.Thread;
        var runner = host.Runner;
        var ruleActivation = tickRules.CreateActivation(host.Game.Scope, lifecycles);
        var reported = false;
        _report = () =>
        {
            if (reported) return;
            reported = true;
            execution.Complete(host, progress.Outcome);
        };
        void FailBattle()
        {
            if (progress.Current.IsFinished) return;
            progress.Fail();
            stopMovement();
            StopAndReport();
        }

        var receiver = new CommandReceiver(command =>
        {
            if (!owner.IsStopping)
                runner.Post(new TransientGameCommand(command));
        });
        var protectedMovement = execution.Protect(new CommandReceiver(command => command.Execute()),
            host.Id, BattleOperation.Movement, () => { });
        var namedMovement = namedActions.Protect(protectedMovement, host.Id, FailureSite.Movement);
        _recoverMovement = run => recovery.Execute(() => namedMovement.Receive(new CallbackCommand(run)));
        var tick = execution.Protect(receiver, host.Id, BattleOperation.Tick, FailBattle);
        tick = namedActions.Protect(tick, host.Id, FailureSite.Tick, FailBattle);
        var ticks = createTicks(tick);
        _stop = () =>
        {
            ticks.Stop.Execute();
            try { ruleActivation.Suspend(); }
            finally { tickRules.PauseClock(); }
        };
        return new GameActivation(() =>
        {
            if (progress.Current.IsFinished)
            {
                _report();
                return;
            }
            ruleActivation.Activate();
            if (progress.Current is { HasStarted: true, IsFinished: false })
                tickRules.ResumeClock();
            ticks.Start.Execute();
        }, _stop);
    }
}
