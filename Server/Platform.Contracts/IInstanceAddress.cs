namespace Platform.Contracts;

public interface IInstanceAddress
{
    string Application { get; }
    string Tenant { get; }
    string Instance { get; }
}
