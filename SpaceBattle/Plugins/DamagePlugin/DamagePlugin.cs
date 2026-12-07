using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class DamagePlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(GamePluginDependencies.ActorAdmission, _ => ValidateActor);
        registration.RegisterItemProperties("Ship", "Health?", "Destroyed?");
        registration.RegisterItemProperties("Tanker", "Health?", "Destroyed?");
        registration.RegisterInitialProperty(new GamePluginInitialProperty(nameof(IDamageTarget.Health), ["Ship", "Tanker"],
            RuleParameterSchema.Integer("Начальное здоровье", minimum: 1, maximum: 100) with { Unit = "HP" }));
        registration.RegisterGeneratedAdapters([typeof(IDamageTarget), typeof(IDamageSource)], []);
        registration.RegisterGeneratedCommands(typeof(DestroyIfDeadCommand));
        registration.RegisterCommand("Context.ApplyDamage", (services, args) =>
        {
            var context = (ICommandContext)args[0];
            return new ApplyDamageCommand(
                services.Resolve<IDamageTarget>(GeneratedNames.AdapterDependency(typeof(IDamageTarget)), context.GetItem("Target")),
                services.Resolve<IDamageSource>(GeneratedNames.AdapterDependency(typeof(IDamageSource)), context.GetItem("Source")));
        });
        registration.RegisterCommand("Context.DestroyIfDead", (services, args) =>
            services.Resolve<ICommand>(GeneratedNames.CommandDependency(typeof(DestroyIfDeadCommand)), ((ICommandContext)args[0]).GetItem("Target")));
        registration.RegisterCommand("Context.Hit", (services, args) => new MacroCommand([
            services.Resolve<ICommand>("Context.ApplyDamage", args),
            services.Resolve<ICommand>("Context.DestroyIfDead", args)
        ]));
    }

    internal static void ValidateActor(IGameItem item)
    {
        if (BattleItemProperties.IsDestroyed(item))
            throw new InvalidOperationException("The ship is out of action.");
    }
}
