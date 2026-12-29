using Adapters.Execution;
using Platform.Runtime;

internal static class HostBuilder
{
    public static ApplicationHost Single(string path) =>
        FromInstallation(path, HostedProfile.Start);

    public static ApplicationHost Requests(string path, string data, string subject) =>
        FromInstallation(path, (settings, packages, workers, lifetime, args) =>
            RequestProfile.Start(new Address(packages.ApplicationId, settings.Tenant, settings.Instance),
                settings.Fingerprint(), settings.Owner, packages.Modules, data, subject,
                new WorkerAccess(workers), RequestConsole.ReadCommands, lifetime, args));

    private static ApplicationHost FromInstallation(string file,
        Func<Installation, InstallationPackages, WorkerHost, ResourceGroup, string[], Task> start)
    {
        var path = Path.GetFullPath(file);
        var settings = Wire.Read<Installation>(File.ReadAllText(path));
        return new ApplicationHost(settings.Workers, (workers, lifetime, args) =>
            start(settings, lifetime.Own(InstallationPackages.Open(path, settings)), workers, lifetime, args));
    }
}
