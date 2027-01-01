using System.Diagnostics;
using SpaceBattle.Lib;
using Xunit.Abstractions;

namespace SpaceBattle.Tests;

public sealed class TransferThroughputTests(ITestOutputHelper output)
{
    private const int Batch = 128;
    private const string Id = "throughput";

    [Fact]
    public async Task Moving_between_two_workers_preserves_order_at_measured_throughput()
    {
        await using var fixture = new RuntimeFixture(2);
        ThreadRebalanceTests.Configure(fixture);
        var host = fixture.Runtime.Start(Id);
        var restore = fixture.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore);
        var create = fixture.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(RuntimeServiceDependencies.HostFactory);
        var workers = fixture.Runtime.Server.Targets.Select(entry => entry.Thread).ToArray();
        var next = 0;

        async Task Transfer()
        {
            var target = workers.Single(worker => !ReferenceEquals(worker, host.Thread));
            var image = await host.BeginTransfer([], Batch);
            var game = restore(image);
            game.Paused = true;
            await host.RelocateAsync(create(game, target));
            Assert.Same(target, host.Thread);
        }

        async Task Measure(string name, Func<Task> transition, int batches)
        {
            var start = next;
            var original = host.Thread;
            var times = new List<double>();
            var moves = 0;
            var watch = Stopwatch.StartNew();
            foreach (var _ in Enumerable.Range(0, batches))
            {
                var stamp = Stopwatch.GetTimestamp();
                foreach (var number in Enumerable.Range(next, Batch))
                    host.Send(RuntimeFixture.Message(Id, number));
                next += Batch;
                var before = host.Thread;
                await transition();
                if (!ReferenceEquals(before, host.Thread)) moves++;
                await host.Enqueue(static () => { }).WaitAsync(TimeSpan.FromSeconds(30));
                times.Add(Stopwatch.GetElapsedTime(stamp).TotalMilliseconds);
            }
            watch.Stop();
            Assert.Equal(Enumerable.Range(start, next - start), fixture.Seen.Select(item => item.Value));
            fixture.Seen.Clear();
            output.WriteLine(FormattableString.Invariant(
                $"{name} game={Id} startWorker={original.ThreadId} moves={moves} completed={next-start} ops/s={(next-start)/watch.Elapsed.TotalSeconds:F1} batch-p95-ms={times.Order().ElementAt((int)Math.Ceiling(batches * .95)-1):F3}"));
        }

        static Task Stay() => Task.CompletedTask;
        await Measure("warmup", Stay, 20);
        await Measure("warmup", Transfer, 20);
        foreach (var round in Enumerable.Range(1, 5))
        {
            if (round % 2 == 1) await Measure($"control-{round}", Stay, 100);
            await Measure($"transfer-{round}", Transfer, 100);
            if (round % 2 == 0) await Measure($"control-{round}", Stay, 100);
        }
    }
}
