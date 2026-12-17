using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

// Compatibility at the existing JSON host boundary.
public sealed class JsonModuleAdapter(IDataGameModule module) : IGameModule
{
    public IReadOnlyList<IGameCapability> Capabilities { get; init; } = [];
    public void Configure(IGameModuleBuilder builder) => module.Configure(new JsonModuleBuilder(builder, Capabilities));
}
