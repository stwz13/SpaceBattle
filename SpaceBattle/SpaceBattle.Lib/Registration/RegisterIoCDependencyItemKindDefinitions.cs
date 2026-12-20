using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyItemKindDefinitions(string? path, IReadOnlyDictionary<string, string[]> schemas) : ICommand
{
    public string BuiltInDirectory { get; init; } = ItemKindDefinitions.DefaultPath;

    public void Execute()
    {
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        var input = Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
        var declared = ItemKindDefinitions.LoadCatalog(BuiltInDirectory, path, codec, input);
        IItemKindDefinitions definitions = new ItemKindDefinitions(declared);
        var factory = new DefinedGameItemFactory(Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory), definitions);

        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        IoCRegistrar.Register(ItemDependencies.KindDefinitions, args => args.Length == 0
            ? definitions : throw new ArgumentException("Item kind definitions take no arguments."));
        IoCRegistrar.Register(GameItemFactoryDependencies.Factory, _ => factory);
        foreach (var definition in declared.Values)
            new RegisterIoCDependencyItemKind(definition.Kind, schemas.GetValueOrDefault(definition.Kind) ?? []).Execute();
    }

    internal static ItemKindDefinition? FindInScope(string kind)
    {
        // Standalone snapshot registrations can run without server kind definitions.
        if (!TransactionScopeBindings.Inherited().Any(bindings => bindings.ContainsKey(ItemDependencies.KindDefinitions))) return null;
        return Ioc.Resolve<IItemKindDefinitions>(ItemDependencies.KindDefinitions).Find(kind);
    }
}
