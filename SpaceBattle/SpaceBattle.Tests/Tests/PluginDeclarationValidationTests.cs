using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PluginDeclarationValidationTests
{
    [Fact]
    public void A_mechanic_requires_a_registration_callback() =>
        Assert.Throws<ArgumentNullException>("configure", () => new GameMechanic(null!));

    [Theory]
    [InlineData("Outside.Dependency")]
    [InlineData("Plugins.")]
    [InlineData("Plugins.Probe ")]
    public void Dependencies_Require_A_Canonical_Plugin_Key(string key)
    {
        Assert.Throws<ArgumentException>("key", () => Prepare(registration =>
            registration.RegisterDependency(key, (_, _) => "value")));
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData(nameof(IProbe.ReadOnly))]
    public void Property_Writers_Reject_Absent_And_Read_Only_Members(string property)
    {
        Assert.Throws<ArgumentException>("property", () => Prepare(registration =>
            registration.RegisterPropertyWriter<IProbe>(property, (_, _, _, original) => original)));
    }

    [Fact]
    public void Empty_Generated_Command_List_Leaves_The_Package_Installable()
    {
        var package = Prepare(registration =>
        {
            registration.RegisterGeneratedCommands();
            registration.RegisterCommand("Plugins.Probe.Execute", Empty);
        });

        Assert.Equal("validation", package.Name);
    }

    [Fact]
    public void Macro_Key_Must_Be_Extensible_And_Available()
    {
        Assert.Throws<ArgumentException>("macro", () => Prepare(registration =>
            registration.RegisterMacro(new GamePluginMacro("IoC.Register"))));
        Assert.Throws<InvalidOperationException>(() => Prepare(registration =>
        {
            const string key = "Plugins.Probe.Execute";
            registration.RegisterCommand(key, Empty);
            registration.RegisterMacro(new GamePluginMacro(key));
        }));
    }

    [Fact]
    public void Action_Declaration_Requires_Usable_Default_And_Allowed_Steps()
    {
        Assert.Throws<ArgumentException>("action", () => DeclareAction([], ["probe"]));
        Assert.Throws<ArgumentException>("action", () => DeclareAction(["unknown"], ["probe"]));
        Assert.Throws<ArgumentException>("action", () => DeclareAction(["probe"], ["probe", " "]));
    }

    [Fact]
    public void Macro_Arguments_Require_Closed_Non_ByRef_Types()
    {
        Assert.Throws<ArgumentException>("argumentTypes", () => new GamePluginMacro("Plugins.Probe", [null!]));
        Assert.Throws<ArgumentException>("argumentTypes", () => new GamePluginMacro("Plugins.Probe", typeof(List<>)));
        Assert.Throws<ArgumentException>("argumentTypes", () => new GamePluginMacro("Plugins.Probe", typeof(int).MakeByRefType()));
    }

    [Fact]
    public void Dependency_Attributes_Reject_Empty_And_Malformed_Package_Lists()
    {
        Assert.Throws<ArgumentException>("packages", () => new DependsOnAttribute());
        Assert.Throws<ArgumentException>("packages", () => new DependsOnAttribute(" "));
        Assert.Throws<ArgumentException>("packages", () => new DependsOnAttribute("probe "));
    }

    [Fact]
    public void Declaration_Contracts_Reject_Missing_Metadata()
    {
        Assert.Throws<ArgumentException>("name", () => new GamePluginAction(" ", [], []));
        Assert.Throws<ArgumentNullException>("defaultSteps", () => new GamePluginAction("probe", null!, []));
        Assert.Throws<ArgumentNullException>("allowedSteps", () => new GamePluginAction("probe", [], null!));
        Assert.Throws<ArgumentException>("name", () => new GamePluginItemKind(" ", [], false));
        Assert.Throws<ArgumentNullException>("properties", () => new GamePluginItemKind("probe", null!, false));
        Assert.Throws<ArgumentException>("name", () => new GamePluginRule(" ", _ => { }));
        Assert.Throws<ArgumentNullException>("validate", () => new GamePluginRule("probe", null!));
        Assert.Throws<ArgumentNullException>("contract", () => new PluginServiceLifetimeAttribute(null!, "Plugins.Probe"));
        Assert.Throws<ArgumentNullException>("key", () => new PluginServiceLifetimeAttribute(typeof(object), null!));
        var service = GamePluginService<object>.Declare("Plugins.Probe");
        Assert.Throws<ArgumentNullException>("input", () => service.Using<object>(null!));
    }

    private static void DeclareAction(string[] defaults, string[] allowed) =>
        Prepare(registration => registration.RegisterAction(new GamePluginAction("probe", defaults, allowed)));

    private static GamePluginPackage Prepare(Action<IGamePluginRegistration> configure) =>
        GamePluginPackage.Prepare("validation", [new Plugin(configure)]);

    private static ICommand Empty(IGamePluginServices services, object[] arguments) => new EmptyCommand();

    public interface IProbe
    {
        int ReadOnly { get; }
    }

    private sealed class Plugin(Action<IGamePluginRegistration> configure) : IGamePlugin
    {
        public void Configure(IGamePluginRegistration registration) => configure(registration);
    }
}
