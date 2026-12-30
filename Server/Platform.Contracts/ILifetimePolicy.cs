namespace Platform.Contracts;

public interface ILifetimePolicy
{
    bool Supports(Lifetime lifetime);
    bool CanOpen(Lifetime parent, Lifetime child);
    bool CanDependOn(Lifetime consumer, Lifetime dependency);
}
