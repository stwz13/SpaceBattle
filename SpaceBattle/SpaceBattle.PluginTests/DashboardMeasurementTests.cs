using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using System.Net;
using SpaceBattle.Dashboard;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class DashboardMeasurementTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("192.0.2.1", false)]
    [InlineData("::ffff:127.0.0.1", true)]
    [InlineData("127.0.0.1", true)]
    public void Dashboard_Checks_The_Actual_Remote_Address(string? address, bool allowed)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
        context.Request.Host = new HostString("localhost");

        Assert.Equal(allowed, new DashboardAccess(null).Allow(context));
        Assert.Equal(allowed ? 200 : 403, context.Response.StatusCode);
    }

    [Fact]
    public async Task Full_queue_reverses_admission_and_preserves_the_pending_command()
    {
        var queue = new BlockingCommandQueue(1);
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timeout = TimeSpan.FromSeconds(10);
        queue.Add(new CallbackCommand(() =>
        {
            entered.SetResult();
            release.Wait(timeout);
        }));
        var measurements = new LoadMeasurements();
        var worker = new LoadWorker(new LoadScenario(Workload: "inbox", Queue: "fifo", Capacity: 2), measurements, queue);
        try
        {
            await entered.Task.WaitAsync(timeout);
            worker.Submit(false);
            worker.Submit(false);
            var (totals, point) = measurements.Take(1, 1, false);
            Assert.Equal(1, totals.Accepted);
            Assert.Equal(1, totals.Rejected);
            Assert.Equal(1, point.Depth);
        }
        finally
        {
            release.Set();
            worker.Drain();
            await worker.Completion.WaitAsync(timeout);
        }
        Assert.Equal(1, measurements.Take(2, 1, true).Item1.Completed);
    }

    [Fact]
    public async Task History_evicts_the_oldest_completed_run_and_shutdown_prevents_new_runs()
    {
        var lab = new DashboardLoadLab(Microsoft.Extensions.Logging.Abstractions.NullLogger<DashboardLoadLab>.Instance);
        var scenario = new LoadScenario(Workers: 1, Rate: 20);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ids = new List<Guid>();
        try
        {
            for (var index = 0; index < 15; index++)
            {
                var summary = Assert.IsType<LoadRunSummary>(lab.Start(scenario));
                ids.Add(summary.Id);
                var run = Assert.IsType<LoadRun>(lab.Find(summary.Id));
                Assert.True(run.RequestStop());
                await run.Completion.WaitAsync(timeout.Token);
            }
            Assert.Equal(ids.Skip(1).Reverse(), lab.History().Select(run => run.Id));
        }
        finally { await lab.StopAsync(timeout.Token); }
        Assert.Null(lab.Start(scenario));
    }

    [Fact]
    public void Http_Intervals_Use_Inclusive_Latency_Buckets_And_Reject_Out_Of_Range_Status_Classes()
    {
        var interval = new HttpInterval();
        interval.Record(199, false, 0.1);
        interval.Record(499, false, 0.11);
        interval.Record(599, false, 0.25);
        interval.Record(600, false, 0.26);
        interval.Record(200, true, 0.5);

        Assert.Equal(4, interval.Completed);
        Assert.Equal(1, interval.Cancelled);
        Assert.Equal(0, interval.Success);
        Assert.Equal(1, interval.ClientErrors);
        Assert.Equal(1, interval.ServerErrors);
        Assert.Equal(new long[] { 1, 2, 1 }, interval.Histogram.Take(3));
    }

    [Fact]
    public async Task Tracking_Releases_The_In_Flight_Counter_And_Records_A_Disconnected_Request()
    {
        var tracker = new HttpMeasurements();
        var tracked = Route(RoutePatternFactory.Parse("/tracked"), "GET");
        tracker.RegisterRoutes([
            tracked,
            Route(RoutePatternFactory.Parse("/no-method")),
            Route(RoutePatternFactory.Pattern(new[] { RoutePatternFactory.Segment(RoutePatternFactory.LiteralPart("no-text")) }), "GET"),
        ]);
        Assert.Equal(new[] { "GET /tracked" }, tracker.Routes);
        var context = new DefaultHttpContext();
        context.SetEndpoint(tracked);
        context.Request.Method = "GET";
        using var disconnected = new CancellationTokenSource();
        context.RequestAborted = disconnected.Token;
        var index = Assert.IsType<int>(tracker.FindRoute(context));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tracker.Track(context, _ =>
        {
            Assert.Equal(1, tracker.InFlight);
            disconnected.Cancel();
            return Task.FromCanceled(disconnected.Token);
        }, index));

        var interval = Assert.IsType<HttpInterval>(Assert.Single(tracker.TakeInterval()));
        Assert.Equal(1, interval.Cancelled);
        Assert.Equal(0, interval.Completed);
        Assert.Equal(0, tracker.InFlight);
        Assert.Null(Assert.Single(tracker.TakeInterval()));
    }

    [Theory]
    [InlineData("Running", "Stopping")]
    [InlineData("Stopping", "Stopping")]
    [InlineData("Stopped", "Stopped")]
    [InlineData("Created", "Created")]
    [InlineData("Faulted", "Stopped")]
    public void Inactive_Server_Publishes_Its_Workers_State(string worker, string expected) =>
        Assert.Equal(expected, DashboardRuntimeState.Server(false, [new DashboardWorker("worker", 1, worker, 0)]));

    [Fact]
    public void Load_Measurements_Preserve_Overflow_Latencies_And_Failed_Priority_Work()
    {
        var measurements = new LoadMeasurements();
        Assert.True(measurements.Admit(1, 1));
        Assert.False(measurements.Admit(2, 1));
        measurements.Complete(20_000, 30_000, priority: true, failed: true);

        var (total, sample) = measurements.Take(1, 1, draining: true);

        Assert.Equal(0, sample.Depth);
        Assert.Equal(2, total.Offered);
        Assert.Equal(1, total.Accepted);
        Assert.Equal(1, total.Rejected);
        Assert.Equal(1, total.Completed);
        Assert.Equal(1, total.Failed);
        Assert.Equal(20_000, total.PriorityWait.P99);
        Assert.Equal(30_000, total.Work.P99);
        Assert.Equal(total, sample.Counts);
        Assert.Equal(0, measurements.Take(2, 1, draining: false).Point.Counts.Completed);
    }

    [Theory]
    [InlineData("priority")]
    [InlineData("fifo")]
    public async Task Load_Worker_Records_Rejection_If_Its_Queue_Has_Already_Closed(string queue)
    {
        var measurements = new LoadMeasurements();
        var worker = new LoadWorker(new LoadScenario(Workload: "inbox", Queue: queue), measurements);
        worker.Drain();
        await worker.Completion.WaitAsync(TimeSpan.FromSeconds(10));

        worker.Submit(priority: false);

        var (total, sample) = measurements.Take(1, 1, draining: true);
        Assert.Equal(0, sample.Depth);
        Assert.Equal(1, total.Offered);
        Assert.Equal(0, total.Accepted);
        Assert.Equal(1, total.Rejected);
        Assert.Equal(0, total.Completed);
    }

    [Fact]
    public void Dashboard_Retains_One_Hour_And_Rejects_Points_Older_Than_The_Requested_Window()
    {
        var metrics = new DashboardMetrics(new ServerOptions { Queues = new QueueOptions { PriorityQueues = false } });
        var current = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var point = new DashboardPoint(0, current - 120_000, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, []);
        var retention = 3600 / DashboardMetrics.StepSeconds;
        metrics.Publish(point, null);
        foreach (var sequence in Enumerable.Range(1, retention))
            metrics.Publish(point with { Sequence = sequence }, null);
        var all = metrics.Read(60, null, 0, current);
        var minute = metrics.Read(1, all.Epoch, 0, current);

        Assert.Equal("fifo", all.QueueMode);
        Assert.Equal(retention, all.Points.Length);
        Assert.Equal(1, all.Points[0].Sequence);
        Assert.Empty(minute.Points);
    }

    private static Endpoint Route(RoutePattern pattern, params string[] methods)
    {
        var builder = new RouteEndpointBuilder(_ => Task.CompletedTask, pattern, 0);
        if (methods.Length > 0) builder.Metadata.Add(new HttpMethodMetadata(methods));
        return builder.Build();
    }

    [Theory]
    [InlineData(2, false, false, false, false, "complete", "passed")]
    [InlineData(40, false, false, false, false, "complete", "exceeded")]
    [InlineData(2, true, false, false, false, "complete", "exceeded")]
    [InlineData(2, false, true, false, false, "complete", "exceeded")]
    [InlineData(2, false, false, true, false, "stopped", "stopped")]
    [InlineData(2, false, false, true, true, "failed", "failed")]
    public void Load_Run_Reports_The_Outcome_Of_Each_Threshold_And_End_Reason(
        double waitMs, bool rejected, bool workFailed, bool stopped, bool runFailed, string status, string verdict)
    {
        var run = new LoadRun(new LoadScenario());
        var measurements = new LoadMeasurements();
        Assert.True(measurements.Admit(1, 1));
        if (rejected) Assert.False(measurements.Admit(2, 1));
        measurements.Complete(waitMs, 1, priority: false, failed: workFailed);
        var first = measurements.Take(1, 1, draining: false);
        run.Publish(first.Totals, first.Point);
        if (rejected) Assert.False(measurements.Admit(2, 1));
        var second = measurements.Take(2, 1, draining: false);
        run.Publish(second.Totals, second.Point);
        if (stopped) Assert.True(run.RequestStop());

        run.Finish(runFailed);

        var summary = run.Summary();
        Assert.False(run.IsActive);
        Assert.Equal(status, summary.Status);
        Assert.Equal(verdict, summary.Verdict);
        Assert.Equal(rejected ? 1d : (double?)null, summary.FirstRejectionSeconds);
        Assert.False(run.RequestStop());
    }
}
