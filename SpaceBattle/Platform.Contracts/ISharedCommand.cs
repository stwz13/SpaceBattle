namespace Platform.Contracts;

/// <summary>Registered in the server profile. Returns a serializable reply to one local command.</summary>
public interface ISharedCommand
{
    string Name { get; }
    Task<object> Execute(SharedRequest input, IInstanceAccess instances);
}
