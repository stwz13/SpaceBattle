namespace SpaceBattle.Lib;

public sealed class ActionRole<T>
{
    public ActionRole(string name, string permission, Func<T, string> identify)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        ArgumentNullException.ThrowIfNull(identify);
        Name = name;
        Permission = permission;
        Identify = identify;
    }

    public string Name { get; }
    public string Permission { get; }
    public Func<T, string> Identify { get; }
}
