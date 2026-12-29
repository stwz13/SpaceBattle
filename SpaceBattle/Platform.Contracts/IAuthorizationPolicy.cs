namespace Platform.Contracts;

public interface IAuthorizationPolicy
{
    Permission Permission { get; }
    bool Allows(string subject);
}
