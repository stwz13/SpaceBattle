namespace SpaceBattle.Lib;

public sealed class NamedErrorActionModule(NamedErrorOptions options, IEnumerable<INamedErrorAction> handlers) : IBattleExtension
{
    public void Configure(BattleExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.UseNamedErrorActions(new NamedErrorActions(options.Rules, handlers));
    }
}
