using Platform.Contracts;
using Platform.Loader;

namespace Platform.Tests;

public sealed class FactoryRegistrationTests
{
    private sealed record Value(string Text);
    private sealed record Module(Action<IModuleRegistration> Register) : IApplicationModule
    {
        public string Id => "factory";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) => Register(registration);
    }

    public sealed class ModuleWithoutDefaultConstructor(string id) : IApplicationModule
    {
        public string Id => id;
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) { }
    }

    [Fact]
    public void Module_discovery_rejects_an_entry_without_a_default_constructor()
    {
        Assert.Throws<InvalidDataException>(() =>
            ApplicationModuleDiscovery.Create([typeof(ModuleWithoutDefaultConstructor)]));
    }

    [Fact]
    public void Factories_and_constructor_bindings_use_the_same_lifecycle_and_collections()
    {
        var calls = 0;
        var profile = new ProfileBuilder().Add(new Module(registration =>
        {
            registration.ProvideFactory<Value, Value>(() => new Value((++calls).ToString()), Lifetime.Process, multiple: true);
            registration.ProvideFactory<Value, Value>(() => new Value("fixed"), Lifetime.Process, multiple: true);
        })).Build();
        using var first = profile.Start();
        Assert.Equal(new[] { "1", "fixed" }, first.GetAll<Value>().Select(value => value.Text));
        Assert.Same(first.GetAll<Value>()[0], first.GetAll<Value>()[0]);
        Assert.Empty(first.GetAll<IAccess>());
        Assert.Throws<InvalidOperationException>(() => first.GetOptional<Value>());
        using var second = profile.Start();
        Assert.Equal("2", second.GetAll<Value>()[0].Text);
        first.Dispose();
        Assert.Throws<ObjectDisposedException>(() => first.GetAll<Value>());
        Assert.Throws<ArgumentNullException>(() => new ProfileBuilder().Add(new Module(registration =>
            registration.ProvideFactory<Value, Value>(null!, Lifetime.Process))).Build());
        Assert.Throws<InvalidOperationException>(() => new ProfileBuilder().Add(new Module(registration =>
            registration.ProvideFactory<Value, Value>(() => null!, Lifetime.Process))).Build().Start());
    }
}
