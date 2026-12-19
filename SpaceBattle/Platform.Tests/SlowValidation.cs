using Platform.Contracts;

namespace Platform.Tests;

public sealed class SlowValidation : IApplicationModule, IApplication
{
    public string Id => "slow";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) => registration.Provide<IApplication, SlowValidation>(Lifetime.Process);
    public Type StateType => typeof(List<int>);
    public object Create() => new List<int>();
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Validate(object state)
    {
        if (((List<int>)state).Count == 0) return;
        Entered.TrySetResult();
        Release.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
        Finished.TrySetResult();
    }

    public IReadOnlyDictionary<string, IOperation> Operations { get; } = new Dictionary<string, IOperation>
    {
        ["add"] = new Operation<List<int>, int>((_, _, _) => true, (items, _, n, _) =>
        {
            items.Add(n);
            return n;
        })
    };
}
