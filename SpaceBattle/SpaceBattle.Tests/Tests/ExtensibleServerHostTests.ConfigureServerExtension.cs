using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    private sealed class ConfigureServerExtension(Action<BattleExtensionRegistration> configure) : IBattleExtension
    {
        public void Configure(BattleExtensionRegistration registration) => configure(registration);
    }
}
