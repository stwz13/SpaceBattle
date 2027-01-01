using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using SpaceBattle.Dashboard;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class DashboardLifecycleTests
{
    [Fact]
    public void Only_Active_Games_Show_A_Worker()
    {
        Check(RunningHostPhase.Instance, "Running", "worker");
        Check(MovingHostPhase.Instance, "Moving", "worker");
        Check(MovedHostPhase.Instance, "Moved", null);
        Check(StoppedHostPhase.Instance, "Stopped", null);
    }

    private static void Check(IHostPhase state, string name, string? worker)
    {
        var thread = new ServerThread(new BlockingCommandQueue(), new BlockingCommandQueue(), new QueueScheduler(),
            new DeferredExceptionHandler(), new ExceptionFactory());
        var workers = new Dictionary<ICommandTarget, string> { [thread] = "worker" };
        Assert.Equal(new DashboardGame("game", name, worker),
            DashboardSampler.Describe(("game", state, thread), workers));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Disconnect_After_Headers_Preserves_The_Completed_Response(bool started)
    {
        var tracker = new HttpMeasurements();
        static Endpoint Get(string path) => new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse(path), 0,
            new EndpointMetadataCollection(new HttpMethodMetadata(["GET"])), path);
        tracker.RegisterRoutes([Get("/game"), Get("/Dashboard/api")]);
        Assert.Equal(new[] { "GET /game" }, tracker.Routes);
        var context = new DefaultHttpContext { RequestAborted = new CancellationToken(true) };
        context.Features.Set<IHttpResponseFeature>(new Response(started));
        await tracker.Track(context, _ => Task.CompletedTask, 0);
        var interval = Assert.IsType<HttpInterval>(Assert.Single(tracker.TakeInterval()));
        Assert.Equal(started ? 1 : 0, interval.Completed);
        Assert.Equal(started ? 0 : 1, interval.Cancelled);
    }

    private sealed class Response(bool started) : HttpResponseFeature
    {
        public override bool HasStarted => started;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Stopping_Tracks_Pending_Work_Until_Drain_Finishes(bool fail)
    {
        var worker = new PendingWorker();
        var lab = new DashboardLoadLab(NullLogger<DashboardLoadLab>.Instance, (_, _) => worker);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var summary = Assert.IsType<LoadRunSummary>(lab.Start(new LoadScenario(Workers: 1)));
        var run = Assert.IsType<LoadRun>(lab.Find(summary.Id));
        try
        {
            await worker.FirstSubmission.Task.WaitAsync(timeout.Token);
            await Task.Delay(200, timeout.Token);
            Assert.True(run.RequestStop());
            await worker.Draining.Task.WaitAsync(timeout.Token);
            if (!fail)
            {
                while (!run.Details().Points.Any(point => point.Draining)) await Task.Delay(20, timeout.Token);
                Assert.True(run.IsActive);
            }
        }
        finally
        {
            if (fail) worker.Finished.SetException(new InvalidOperationException("Failed to drain"));
            else worker.Finished.SetResult();
            await lab.StopAsync(timeout.Token);
        }
        Assert.Equal(fail ? "failed" : "stopped", run.Summary().Status);
    }

    [Fact]
    public async Task Run_finishes_even_when_reporting_a_startup_failure_throws()
    {
        var worker = new PendingWorker();
        worker.Finished.SetResult();
        var created = 0;
        var lab = new DashboardLoadLab(new FailingLogger(), (_, _) =>
            ++created == 1 ? worker : throw new InvalidOperationException("Worker unavailable"));
        var summary = Assert.IsType<LoadRunSummary>(lab.Start(new LoadScenario(Workers: 2)));
        var run = Assert.IsType<LoadRun>(lab.Find(summary.Id));
        var error = await Assert.ThrowsAsync<IOException>(() => run.Completion.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.IsType<InvalidOperationException>(error.InnerException);
        Assert.True(worker.Draining.Task.IsCompletedSuccessfully);
        Assert.Equal("failed", run.Summary().Status);
    }

    private sealed class FailingLogger : ILogger<DashboardLoadLab>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => throw new IOException("Log unavailable", exception);
    }

    private sealed class PendingWorker : ILoadWorker
    {
        public TaskCompletionSource FirstSubmission { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Draining { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Completion => Finished.Task;
        public void Submit(bool priority) => FirstSubmission.TrySetResult();
        public void Drain() => Draining.SetResult();
    }

    [Fact]
    public async Task Worker_Rejects_Excess_Work_Before_Enqueue()
    {
        var queue = new BlockingCommandQueue();
        using var release = new ManualResetEventSlim();
        var timeout = TimeSpan.FromSeconds(10);
        queue.Add(new CallbackCommand(() => release.Wait(timeout)));
        var measurements = new LoadMeasurements();
        var worker = new LoadWorker(new LoadScenario(Workload: "inbox", Queue: "fifo", Capacity: 4), measurements, queue);
        try
        {
            foreach (var _ in Enumerable.Range(0, 5)) worker.Submit(false);
            var (totals, point) = measurements.Take(1, 1, false);
            Assert.Equal(4, totals.Accepted);
            Assert.Equal(1, totals.Rejected);
            Assert.Equal(4, point.Depth);
        }
        finally
        {
            release.Set();
            worker.Drain();
            await worker.Completion.WaitAsync(timeout);
        }
        Assert.Equal(4, measurements.Take(2, 1, true).Item1.Completed);
    }
}
