using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

internal static class HostedProfile
{
    internal static async Task RunAsync(string profilePath, string[] arguments)
    {
        var path = Path.GetFullPath(profilePath);
        using var packages = InstallationPackages.Open(path, Wire.Read<Installation>(File.ReadAllText(path)));
        var builder = new ProfileBuilder();
        foreach (var module in packages.Modules) builder.Add(module);
        await using var root = await builder.Build().StartAsync();
        await ConsoleErrors.WithMappings(root.GetAll<IErrorMapper<ConsoleFailure>>(), () =>
        {
            root.Get<IHostedApplication>().Run(arguments);
            return Task.CompletedTask;
        });
    }
}
