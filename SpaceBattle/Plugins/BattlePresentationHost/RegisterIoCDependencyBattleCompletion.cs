using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyBattleCompletion(IBattleResultStore? results, Action<string> releaseLobby) : IServerExtension
{
    private readonly Action<string> _releaseLobby = releaseLobby ?? throw new ArgumentNullException(nameof(releaseLobby));

    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        if (results is not null) registration.AddAdmission(new ArchivedGamePolicy(results));
        registration.OnGameReleased(_releaseLobby);
        _ = BattleExecutionExtensions.ConfigurePolicy(registration);
        registration.AfterCommands(log =>
        {
            var completion = new BattleCompletion(results, Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry),
                Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle), log, registration.NotifyGameReleased);
            registration.DecorateBattleExecution(inner => new ArchiveBattleExecution(inner, completion));
        });
    }
}
