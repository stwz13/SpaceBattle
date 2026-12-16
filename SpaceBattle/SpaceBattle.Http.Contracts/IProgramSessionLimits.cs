namespace SpaceBattle.Http;

public interface IProgramSessionLimits
{
    TimeSpan ExecutionTimeout { get; }
}
