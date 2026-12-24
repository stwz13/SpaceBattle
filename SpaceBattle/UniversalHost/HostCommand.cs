using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

public static class HostCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        if (args is ["--serve", var serverProfile, ..])
        {
            await HostedProfile.RunAsync(serverProfile, args[2..]);
            return;
        }

        if (args.Length < 3) throw new ArgumentException("Supply profile, data directory and trusted local subject.");
        var path = Path.GetFullPath(args[0]);
        var profile = Wire.Read<Installation>(File.ReadAllText(path));
        using var packages = InstallationPackages.Open(path, profile);
        var builder = new ProfileBuilder().Add(new ExecutionModule()).Add(ManagementProfile.Create());
        foreach (var module in packages.Modules) builder.Add(module);
        await using var root = await builder.Build().StartAsync();
        var address = new Address(packages.ApplicationId, profile.Tenant, profile.Instance);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        IJournalStore OpenStore(string location)
        {
            if (!Uri.TryCreate(location, UriKind.Absolute, out var url) || url.IsFile)
                return new FileStore(location);
            if (url.Scheme != Uri.UriSchemeHttps && !(url.IsLoopback && url.Scheme == Uri.UriSchemeHttp))
                throw new ArgumentException("Registry requires HTTPS.");
            client.BaseAddress = url;
            var token = Environment.GetEnvironmentVariable("REGISTRY_TOKEN") ?? throw new InvalidOperationException("Missing node credential.");
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            return new RemoteStore(client);
        }

        var store = OpenStore(args[1]);
        var subject = args[2];
        var snapshots = new ModuleSnapshots(root.Get<IApplication>());
        var access = root.GetOptional<IAccess>() ?? new LocalAccess();
        var codec = root.GetOptional<ICheckpointCodec>() ?? new JsonCheckpoint();
        await using var instance = new Instance(root, address, profile.Fingerprint(),
            profile.Owner, store, access, metrics: root.GetOptional<IMeasurements>());
        if (args.Length > 3)
        {
            root.Get<ManagementCommands>().Execute(args[3],
                new ManagementContext(instance, subject, snapshots, codec, access, Console.Out), args[4..]);
            return;
        }
        instance.Recover();
        while (Console.ReadLine() is { } line)
        {
            try { Console.WriteLine(Wire.Write(await instance.Invoke(subject, Wire.Read<Request>(line)))); }
            catch (System.Text.Json.JsonException) { Console.WriteLine(Wire.Write(new Reply(Guid.NewGuid(), 0, Error: Failure.InvalidInput))); }
        }
    }
}
