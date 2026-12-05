namespace SpaceBattle.Lib;

internal sealed record GeneratedStrategy(string Key, Type Type, Func<object[], object> Create,
    string? InheritedProperty = null, string? Dependency = null);
