using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

public static class HostCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        if (args is ["--shared", var manifest, var data, var subject, ..])
        {
            await SharedHost.RunAsync(manifest, data, subject, args[4..]);
            return;
        }
        if (args is ["--serve", var serverProfile, ..])
        {
            await HostedProfile.RunAsync(serverProfile, args[2..]);
            return;
        }

        if (args.Length < 3) throw new ArgumentException("Supply profile, data directory and trusted local subject.");
        var path = Path.GetFullPath(args[0]);
        var profile = Wire.Read<Installation>(File.ReadAllText(path));
        using var packages = InstallationPackages.Open(path, profile);
        await using var workers = profile.Workers.Create();
        var address = new Address(packages.ApplicationId, profile.Tenant, profile.Instance);
        var access = new WorkerAccess(workers);
        await using var scope = await RequestProfile.Open(address, profile, packages.Modules, args[1], args[2], access, ReadCommands);
        await using var session = await scope.Get<StartRequestSession>()(scope, access, args[3..]);
    }

    private static async Task ReadCommands(ManagementContext context)
    {
        while (Console.ReadLine() is { } line)
        {
            try { Console.WriteLine(Wire.Write(await context.Instance.Invoke(context.Subject, Wire.Read<Request>(line)))); }
            catch (System.Text.Json.JsonException) { Console.WriteLine(Wire.Write(new Reply(Guid.NewGuid(), 0, Error: Failure.InvalidInput))); }
        }
    }
}
