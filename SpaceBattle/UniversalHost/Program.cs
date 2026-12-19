using Adapters.Execution;
using Platform.Contracts;
using Platform.Loader;
using Platform.Runtime;

if (args.Length < 3) throw new ArgumentException("Supply profile, data directory and trusted local subject.");
var path = Path.GetFullPath(args[0]);
var profile = Wire.Read<Installation>(File.ReadAllText(path));
ApplicationPackage Open(PackageIdentity identity) => ApplicationPackage.Open(
    Path.Combine(Path.GetDirectoryName(path)!, identity.Id + ".dll"), identity);
using var app = Open(profile.Application);
using var extensions = profile.Extensions == null ? null : Open(profile.Extensions);
var builder = new ProfileBuilder().Add(new ExecutionModule());
foreach (var module in app.Modules.Concat(extensions?.Modules ?? [])) builder.Add(module);
await using var root = await builder.Build().StartAsync();
var address = new Address(app.Modules.Single().Id, profile.Tenant, profile.Instance);
using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
IJournalStore store;
if (Uri.TryCreate(args[1], UriKind.Absolute, out var url) && !url.IsFile)
{
    if (url.Scheme != Uri.UriSchemeHttps && !(url.IsLoopback && url.Scheme == Uri.UriSchemeHttp))
        throw new ArgumentException("Registry requires HTTPS.");
    client.BaseAddress = url;
    var token = Environment.GetEnvironmentVariable("REGISTRY_TOKEN") ?? throw new InvalidOperationException("Missing node credential.");
    client.DefaultRequestHeaders.Authorization = new("Bearer", token);
    store = new RemoteStore(client);
}
else store = new FileStore(args[1]);
var subject = args[2];
var snapshots = new ModuleSnapshots(root.Get<IApplication>());
var access = extensions == null ? new LocalAccess() : root.Get<IAccess>();
var codec = extensions == null ? new JsonCheckpoint() : root.Get<ICheckpointCodec>();
await using var instance = new Instance(root, address, Wire.Hash(new { profile.Application, profile.Extensions }),
    profile.Owner, store, access, metrics: extensions == null ? null : root.Get<IMeasurements>());
if (args.Length > 3)
{
    var commands = new ManagementCommands();
    new TransferCommands(instance, subject).Register(commands);
    new SnapshotCommands(instance, subject, snapshots, codec, access).Register(commands);
    new MaintenanceCommands(instance, subject, access).Register(commands);
    commands.Execute(args[3], args[4..]);
    return;
}
instance.Recover();
while (Console.ReadLine() is { } line)
{
    try { Console.WriteLine(Wire.Write(await instance.Invoke(subject, Wire.Read<Request>(line)))); }
    catch (System.Text.Json.JsonException) { Console.WriteLine(Wire.Write(new Reply(Guid.NewGuid(), 0, Error: Failure.InvalidInput))); }
}

public record Installation(PackageIdentity Application, string Tenant, string Instance, Owner Owner, PackageIdentity? Extensions = null);
