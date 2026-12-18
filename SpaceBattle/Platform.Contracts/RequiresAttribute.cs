namespace Platform.Contracts;

[AttributeUsage(AttributeTargets.Parameter)]
public sealed class RequiresAttribute(int version) : Attribute
{
    public int Version { get; } = version;
}
