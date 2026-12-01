using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class MeteorAccessExtension : IServerExtension
{
    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.AddOptions(MeteorAccessComposition.Configure);
        registration.AfterCommands(_ => new RegisterIoCDependencyMeteors().Execute());
    }
}
