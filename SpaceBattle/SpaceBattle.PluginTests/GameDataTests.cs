using System.Reflection;
using SpaceBattle.Contracts;
using SpaceBattle.Modules;

namespace SpaceBattle.PluginTests;

public sealed class GameDataTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Same_module_runs_both_codecs_and_resumes_in_the_other_format(bool json)
    {
        IGameDataCodec first = json ? new JsonGameDataCodec() : new XmlGameDataCodec();
        IGameDataCodec second = json ? new XmlGameDataCodec() : new JsonGameDataCodec();
        var assembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "LampProbe.dll"));
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name == "System.Text.Json");
        var type = assembly.ExportedTypes.Single(t => typeof(IDataGameModule).IsAssignableFrom(t));
        var game = (IDataGameModule)Activator.CreateInstance(type)!;
        var source = new Host(first);
        game.Configure(source);
        var input = assembly.ExportedTypes.Single(t => t.Name == "SwitchInput");
        var state = assembly.ExportedTypes.Single(t => t.Name == "LampState");
        Exercise(input, state, source, first, second, game);
    }

    private static void Exercise(Type input, Type state, Host source, IGameDataCodec first, IGameDataCodec second, IDataGameModule game)
    {
        var command = Activator.CreateInstance(input)!;
        input.GetProperty("Id")!.SetValue(command, "switch");
        string Encode(IGameDataCodec codec) =>
            (string)typeof(IGameDataCodec).GetMethod("Write")!.MakeGenericMethod(input).Invoke(codec, [command])!;
        object Decode(string document) =>
            typeof(IGameDataCodec).GetMethod("Read")!.MakeGenericMethod(state).Invoke(first, [document])!;
        var before = source.Save();
        Assert.Throws<FormatException>(() => source.Execute("!"));
        Assert.Equal(before, source.Save());
        source.Execute(Encode(first));
        Assert.True((bool)state.GetProperty("Lit")!.GetValue(Decode(source.View()))!);
        var saved = Decode(source.Save());
        var converted = (string)typeof(IGameDataCodec).GetMethod("Write")!.MakeGenericMethod(state).Invoke(second, [saved])!;
        var target = new Host(second);
        game.Configure(target);
        target.Restore(converted);
        Assert.Equal(converted, target.View());
        target.Execute(Encode(second));
        Assert.NotEqual(converted, target.View());
    }

    [Fact]
    public void Missing_data_and_dtd_are_rejected()
    {
        Assert.Throws<FormatException>(() => new JsonGameDataCodec().Read<string>("null"));
        Assert.Throws<FormatException>(() => new XmlGameDataCodec().Read<string>("<!DOCTYPE foo><foo/>"));
    }

    private sealed class Host(IGameDataCodec codec) : IDataGameBuilder
    {
        internal Action<string> Execute { get; set; } = null!;
        internal Func<string> Save { get; set; } = null!;
        internal Func<string> View { get; set; } = null!;
        internal Action<string> Restore { get; set; } = null!;

        public void OwnedItem(string kind, string id, Func<IReadOnlyList<string>, string> owner) =>
            Assert.Equal("alice", owner(["alice"]));

        public IDataGameState<T> State<T>(string name, Func<T> create) where T : class =>
            new EncodedGameState<T>(new Port<T>(this, create()), codec);
    }

    private sealed class Port<T>(Host host, T state) : IEncodedState<T> where T : class
    {
        public void Command(string name, Action<T, string, string> execute) =>
            host.Execute = text => execute(state, "alice", text);
        public void Project(Func<T, string, string> read) => host.View = () => read(state, "alice");
        public void Snapshot(string section, Func<T, string> save, Action<T, string> restore)
        {
            host.Save = () => save(state);
            host.Restore = text => restore(state, text);
        }
    }
}
