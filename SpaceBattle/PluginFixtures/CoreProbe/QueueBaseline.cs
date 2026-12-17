using SpaceBattle.Lib;
using System.Diagnostics;

internal static class QueueBaseline
{
    internal static void Measure()
    {
        const int depth = 10000;
        var scheduler = new QueueScheduler();
        var times = new double[depth];
        foreach (var index in Enumerable.Range(0, depth))
        {
            var start = Stopwatch.GetTimestamp();
            scheduler.Add(new CallbackCommand(() => times[index] = Stopwatch.GetElapsedTime(start).TotalMilliseconds));
        }
        foreach (var _ in times) scheduler.Select().Execute();
        Array.Sort(times);
        Console.WriteLine($"depth={depth} p95_ms={times[depth * 95 / 100]:F3} working_set={Environment.WorkingSet}");
    }
}
