namespace Platform.Contracts;

/// <summary>Projects an authorized receipt without changing its identity, version or status.</summary>
public interface IReceiptQuery
{
    string Name { get; }
    string? Project(string? value);
}
