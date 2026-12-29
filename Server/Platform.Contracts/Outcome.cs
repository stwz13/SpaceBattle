namespace Platform.Contracts;

public abstract record Outcome<T>
{
    private Outcome() { }
    public sealed record Success(T Value, long Version) : Outcome<T>;
    public sealed record Rejected(Failure Reason) : Outcome<T>;
}
