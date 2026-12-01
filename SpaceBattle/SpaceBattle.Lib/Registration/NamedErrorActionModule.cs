namespace SpaceBattle.Lib;

public sealed class NamedErrorActionModule(NamedErrorOptions options, IEnumerable<INamedErrorAction> handlers) : IServerExtension
{
    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.UseNamedErrorActions(new NamedErrorActions(options.Rules, handlers));
    }
}
