using SpaceBattle.Lib;
using SpaceBattle.Modules;

namespace SpaceBattle.PluginTests;

public sealed class AdapterTests
{
    private sealed class TestAdapter(int priority, Action create) : IGameExportAdapter
    {
        public int Priority => priority;
        public bool Supports(Type type) => type.Name == "Lamp";
        public IGamePlugin Create(Type type)
        {
            create();
            return new GameMechanic(r => r.RegisterCommand(MessageDependencies.CommandKey("LampTest"),
                (_, _) => new CallbackCommand(() => { })));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Discovery_is_deterministic_before_activation(bool validation)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestPlugins", "LampProbe.dll");
        var calls = 0;
        var adapter = new TestAdapter(100, () => calls++);
        var ambiguous = new GamePackageReader([], [adapter, adapter]);
        Assert.Throws<FormatException>(() => ambiguous.Read("lamp", path, validateOnly: validation));
        Assert.Equal(0, calls);
        var failing = new TestAdapter(200, () => throw new InvalidOperationException());
        Assert.Throws<FormatException>(() =>
            new GamePackageReader([], [adapter, failing]).Read("lamp", path, validateOnly: validation));
        Assert.Equal(0, calls);
        Assert.Equal("lamp", new GamePackageReader([], [adapter]).Read("lamp", path, validateOnly: validation).Name);
        Assert.Equal(1, calls);
    }
}
