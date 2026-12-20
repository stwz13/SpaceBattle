namespace SpaceBattle.Dashboard;

internal static class LoadProfiles
{
    private static readonly IReadOnlyDictionary<string, Func<double, int, double>> Demand =
        new Dictionary<string, Func<double, int, double>>(StringComparer.Ordinal)
        {
            ["steady"] = static (time, _) => time,
            ["ramp"] = static (time, duration) => .2 * time + .4 * time * time / duration,
            ["burst"] = Burst
        };

    public static bool Contains(string? profile) => profile is not null && Demand.ContainsKey(profile);

    public static double At(string profile, double seconds, int duration) => Demand[profile](seconds, duration);

    private static double Burst(double time, int _)
    {
        var slice = time % 5;
        return 2 * Math.Floor(time / 5) + .25 * Math.Min(slice, 4) + Math.Max(0, slice - 4);
    }
}
