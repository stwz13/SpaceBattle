using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    private sealed class ConfigureServerExtension(Action<ServerExtensionRegistration> configure) : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => configure(registration);
    }
}
