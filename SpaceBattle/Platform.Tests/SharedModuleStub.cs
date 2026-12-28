using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

internal sealed class SharedModuleStub : IApplicationModule, IApplication
{
    public int? ExecutedOn { get; private set; }
    public string Id => "stub";
    public int SdkVersion => 1;
    public Type StateType => typeof(List<int>);
    public object Create() => new List<int>();
    public void Validate(object state) { }
    public void Configure(IModuleRegistration registration)
    {
        registration.ProvideFactory<IApplication, SharedModuleStub>(() => this, Lifetime.Process);
        registration.Provide<IAccess, LocalAccess>(Lifetime.Process);
        registration.Provide<ICheckpointCodec, JsonCheckpoint>(Lifetime.Process);
    }

    public IReadOnlyDictionary<string, IOperation> Operations { get; }

    public SharedModuleStub()
    {
        Operations = new Dictionary<string, IOperation>
        {
            ["step"] = new Operation<List<int>, int>((_, _, _) => true, (values, _, n, _) =>
            {
                ExecutedOn = Environment.CurrentManagedThreadId;
                values.Add(n);
                return values.Count;
            })
        };
    }
}
