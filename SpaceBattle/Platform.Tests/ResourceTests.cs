using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class ResourceTests
{
    private sealed class Log { public List<string> Calls { get; } = []; }
    private sealed class AsyncOnly(Log log) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Task.Yield();
            log.Calls.Add("async");
        }
    }
    private sealed class Both(Log log) : IDisposable, IAsyncDisposable
    {
        public void Dispose() => log.Calls.Add("sync");
        public ValueTask DisposeAsync() { log.Calls.Add("both"); return default; }
    }
    private sealed class FailureOnClose : IDisposable
    {
        public void Dispose() => throw new IOException();
    }
    private sealed class Broken { public Broken() => throw new ArgumentException(); }
    private sealed record Resources(bool Fail, bool Break) : IApplicationModule
    {
        public string Id => "resources";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration r)
        {
            r.Provide<Log, Log>(Lifetime.Process);
            r.Provide<AsyncOnly, AsyncOnly>(Lifetime.Call);
            r.Provide<Both, Both>(Lifetime.Call);
            if (Fail) r.Provide<FailureOnClose, FailureOnClose>(Lifetime.Call);
            if (Break) r.Provide<Broken, Broken>(Lifetime.Call);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Reverse_cleanup_survives_failed_activation_and_concurrent_close(bool fail, bool broken)
    {
        await using var root = await new ProfileBuilder().Add(new Resources(fail, broken)).Build().StartAsync();
        await using var instance = await root.OpenInstanceAsync();
        Assert.Throws<InvalidOperationException>(() => instance.OpenCall());
        foreach (var _ in Enumerable.Range(0, 3))
        {
            if (broken)
            {
                var error = await Assert.ThrowsAsync<AggregateException>(() => instance.OpenCallAsync().AsTask());
                Assert.Equal(2, error.InnerExceptions.Count);
                continue;
            }
            var call = await instance.OpenCallAsync();
            Assert.Throws<InvalidOperationException>(() => call.Dispose());
            var close = Task.WhenAll(call.DisposeAsync().AsTask(), call.DisposeAsync().AsTask());
            if (fail) await Assert.ThrowsAsync<AggregateException>(() => close);
            else await close;
        }
        Assert.Equal(["both", "async", "both", "async", "both", "async"], root.Get<Log>().Calls);
    }
}
