using System.Runtime.CompilerServices;

namespace SpaceBattle.Lib;

public static class BattleExecutionExtensions
{
    private static readonly ConditionalWeakTable<ServerExtensionRegistration, Settings> Policies = new();

    public static void UseBattleExecution(this ServerExtensionRegistration registration, IBattleExecutionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ConfigurePolicy(registration).Policy = policy;
    }

    public static void DecorateBattleExecution(this ServerExtensionRegistration registration,
        Func<IBattleExecutionPolicy, IBattleExecutionPolicy> decorate)
    {
        ArgumentNullException.ThrowIfNull(decorate);
        var settings = ConfigurePolicy(registration);
        settings.Policy = decorate(settings.Policy);
    }

    public static void RegisterBattleExecution(this ServerExtensionRegistration registration) => ConfigurePolicy(registration);

    public static IBattleExecutionPolicy CurrentExecution() => BattleExecution.Current();

    private static Settings ConfigurePolicy(ServerExtensionRegistration registration) => Policies.GetValue(registration, owner =>
    {
        var settings = new Settings();
        owner.AfterCommands(_ => IoCRegistrar.Register(BattleExecution.Policy, _ => settings.Policy));
        return settings;
    });

    internal sealed class Settings
    {
        public IBattleExecutionPolicy Policy { get; set; } = new StandardBattleExecution();
    }
}
