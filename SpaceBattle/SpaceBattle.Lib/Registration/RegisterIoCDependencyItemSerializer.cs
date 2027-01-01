using App;
using ICommand = Platform.Runtime.ICommand;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyItemSerializer(
    IReadOnlyDictionary<string, string[]>? optionalProperties = null) : ICommand
{
    public void Execute()
    {
        RegisterDefault(SerializationDependencies.ItemSchema, () => new IoCItemSchema());
        RegisterDefault(SerializationDependencies.ItemSerializer, Create);
    }

    private IItemSerializer Create()
    {
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        var serializer = new ItemSerializer(codec, Ioc.Resolve<IItemSchema>(SerializationDependencies.ItemSchema));
        if (optionalProperties is not null)
            serializer.Enrich = new OptionalItemSnapshotProperties(codec, optionalProperties).Apply;
        return serializer;
    }

    private static void RegisterDefault(string key, Func<object> create)
    {
        if (TransactionScopeBindings.Inherited().Any(scope => scope.ContainsKey(key))) return;
        IoCRegistrar.Register(key, args => args.Length == 0
            ? create() : throw new ArgumentException($"'{key}' takes no arguments."));
    }
}
