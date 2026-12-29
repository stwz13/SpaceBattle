public static class HostCommand
{
    public static Task ExecuteAsync(string[] args) => args switch
    {
        ["--shared", var manifest, var data, var subject, ..] =>
            SharedHost.RunAsync(manifest, data, subject, args[4..]),
        ["--serve", var profile, ..] => HostBuilder.Single(profile).RunAsync(args[2..]),
        [var profile, var data, var subject, ..] =>
            HostBuilder.Requests(profile, data, subject).RunAsync(args[3..]),
        _ => throw new ArgumentException("Supply profile, data directory and trusted local subject.")
    };
}
