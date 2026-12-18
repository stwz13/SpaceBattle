namespace Platform.Contracts;

public enum Permission { Execute, View, Result, Manage, Export, Transfer }
public sealed record Request(Guid Id, string Name, string Arguments, int Schema = 1, long? Expected = null);
public sealed record Reply(Guid Id, long Version, string? Value = null, Failure? Error = null, bool Pending = false);
public interface IEndpoint
{
    Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default);
}

public interface IOperation
{
    Type Input { get; }
    bool Query { get; }
    bool Allows(object state, string subject, object input);
    object Apply(object state, CallContext context, object input, long version);
}

public sealed class Operation<TState, TInput>(Func<TState, string, TInput, bool> allows,
    Func<TState, CallContext, TInput, long, object> apply, bool query = false) : IOperation
{
    public Type Input => typeof(TInput);
    public bool Query => query;
    public bool Allows(object state, string subject, object input) => allows((TState)state, subject, (TInput)input);
    public object Apply(object state, CallContext context, object input, long version) =>
        apply((TState)state, context, (TInput)input, version);
}

public interface IApplication
{
    Type StateType { get; }
    object Create();
    void Validate(object state);
    IReadOnlyDictionary<string, IOperation> Operations { get; }
}

public sealed class Rejection(Failure reason) : Exception
{
    public Failure Reason { get; } = reason;
}

public interface IAccess
{
    bool Allows(string subject, Permission permission);
}
public interface ICheckpointCodec
{
    byte[] Encode(byte[] data);
    byte[] Decode(byte[] data);
}
public interface IMeasurements
{
    void Record(string metric, double value);
}
public interface IEventSink
{
    /// <summary>Delivery is at least once. Deduplicate by eventId across retries and ownership changes.</summary>
    void Deliver(string eventId, string name, long version);
}

public interface ISectionedApplication : IApplication
{
    IReadOnlyList<StateSection> Sections { get; }
}

public sealed record StateSection(string Module, string Name, int Schema, bool Required, Type DataType,
    Func<object, object> Capture, Action<object, object> Restore);
