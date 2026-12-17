using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Ioc = App.Ioc;

namespace SpaceBattle.Tests;

public sealed class PublicMechanicContractTests
{
    [Fact]
    public void Registration_Uses_Adapters_From_The_Executing_Scope_And_Keeps_Role_Order()
    {
        new InitCommand().Execute();
        const string key = "Tests.Pair.Copy";
        var target = new TestGameItem();
        var source = new TestGameItem();
        var context = new CommandContext([new("to", target), new("from", source)]);
        var registration = ContextCommandRegistration.ForPair<IGameItem, IGameItem>(key, "to", "from",
            (to, from) => new CallbackCommand(() => to.SetProperty("value", from.GetProperty("value"))));

        foreach (var value in new[] { 7, 11 })
        {
            using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();
            var local = new TestGameItem();
            local.SetProperty("value", value);
            IoCRegistrar.Register(GeneratedNames.AdapterDependency(typeof(IGameItem)),
                args => ReferenceEquals(args[0], source) ? local : target);
            registration.Execute();
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<ICommand>(key, new object()));
            Assert.Throws<KeyNotFoundException>(() =>
                Ioc.Resolve<ICommand>(key, new CommandContext([new("to", target)])));
            Ioc.Resolve<ICommand>(key, context).Execute();
            Assert.Equal(value, target.GetProperty("value"));
        }
    }

    [Fact]
    public void Invalid_Roles_And_Missing_Factory_Are_Rejected_Before_Registration()
    {
        Assert.Throws<ArgumentNullException>("create", () =>
            ContextCommandRegistration.ForPair<object, object>("key", "a", "b", null!));
        Assert.Throws<ArgumentException>("sourceRole", () =>
            ContextCommandRegistration.ForPair<object, object>("key", "a", "a", (_, _) => throw new Exception()));
    }

    [Fact]
    public void File_Uses_Registered_Format_And_Only_Falls_Back_For_Unknown_Extensions()
    {
        var reader = new Mock<IGameInputFormatReader>();
        reader.SetupGet(r => r.Format).Returns("custom");
        reader.Setup(r => r.Read("example")).Returns(new Dictionary<string, object?> { ["id"] = "custom" });
        reader.Setup(r => r.Read("invalid")).Throws<FormatException>();
        IGameInputFacade input = new GameInputFacade([reader.Object, new JsonGameInputReader()]);
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var custom = path + ".CUSTOM";
        try
        {
            File.WriteAllText(custom, "example");
            Assert.Equal("custom", input.ReadDocumentFile(custom)["id"]);
            File.WriteAllText(custom, "invalid");
            Assert.Throws<FormatException>(() => input.ReadDocumentFile(custom));
            File.WriteAllText(path, """{"id":"default"}""");
            Assert.Equal("default", input.ReadDocumentFile(path)["id"]);
            Assert.Throws<ArgumentException>("path", () => input.ReadDocumentFile(" "));
            Assert.Throws<ArgumentNullException>("input", () => GameInputDocuments.ReadDocumentFile(null!, path));
        }
        finally
        {
            File.Delete(custom);
            File.Delete(path);
        }
    }
}
