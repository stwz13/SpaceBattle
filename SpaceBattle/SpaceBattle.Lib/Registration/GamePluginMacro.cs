namespace SpaceBattle.Lib;

/// <summary>An open macro command and the arguments passed to each of its steps.</summary>
public sealed class GamePluginMacro
{
    public GamePluginMacro(string key, params Type[] argumentTypes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(argumentTypes);
        if (argumentTypes.Any(type => type is null || type.ContainsGenericParameters || type.IsByRef))
            throw new ArgumentException("A macro requires concrete argument types.", nameof(argumentTypes));
        Key = key;
        ArgumentTypes = Array.AsReadOnly(argumentTypes.ToArray());
    }

    public string Key { get; }
    public IReadOnlyList<Type> ArgumentTypes { get; }

    internal bool Accepts(object[] args) =>
        args.Length == ArgumentTypes.Count && ArgumentTypes.Zip(args).All(pair => pair.First.IsInstanceOfType(pair.Second));
}
