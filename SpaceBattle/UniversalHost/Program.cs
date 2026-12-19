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
var access = extensions == null ? new LocalAccess() : root.Get<IAccess>();
var codec = extensions == null ? new JsonCheckpoint() : root.Get<ICheckpointCodec>();
await using var instance = new Instance(root, address, Wire.Hash(new { profile.Application, profile.Extensions }),
    profile.Owner, store, access, metrics: extensions == null ? null : root.Get<IMeasurements>());
if (args.Length > 3)
{
    void Migrate()
    {
        if (!access.Allows(subject, Permission.Manage) || !access.Allows(subject, Permission.Export))
            throw new Rejection(Failure.Forbidden);
        var legacy = Checkpoints.Read(args[4], codec);
        instance.ValidateSnapshot(subject, legacy);
        snapshots.Save(args[5], legacy, codec, createOnly: true);
    }

    void Deliver()
    {
        if (!access.Allows(subject, Permission.Manage)) throw new Rejection(Failure.Forbidden);
        instance.Deliver(new EventInbox(args[4]));
    }

    var commands = new Dictionary<string, Action>(StringComparer.Ordinal)
    {
        ["migrate-v1"] = Migrate,
        ["prepare"] = () => Console.WriteLine(Wire.Write(instance.Prepare(subject, Guid.Parse(args[4]), args[5]))),
        ["resume-transfer"] = () => instance.ResumeTransfer(subject, Guid.Parse(args[4])),
        ["take"] = () => instance.TakeOver(subject, Wire.Read<Move>(File.ReadAllText(args[4]))),
        ["cancel"] = () => instance.Cancel(subject, Guid.Parse(args[4])),
        ["save"] = () => snapshots.Save(args[4], instance.Export(subject), codec),
        ["restore"] = () => instance.Restore(subject, snapshots.Read(args[4], codec)),
        ["resume"] = () => instance.Resume(subject, Guid.Parse(args[4])),
        ["deliver"] = Deliver,
        ["assemblies"] = () => Console.WriteLine(Wire.Write(
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).Order().ToArray()))
    };
    var execute = commands.GetValueOrDefault(args[3]) ?? throw new ArgumentException("Unknown management operation.");
    execute();
    return;
}
instance.Recover();
while (Console.ReadLine() is { } line)
{
    try { Console.WriteLine(Wire.Write(await instance.Invoke(subject, Wire.Read<Request>(line)))); }
    catch (System.Text.Json.JsonException) { Console.WriteLine(Wire.Write(new Reply(Guid.NewGuid(), 0, Error: Failure.InvalidInput))); }
}

public record Installation(PackageIdentity Application, string Tenant, string Instance, Owner Owner, PackageIdentity? Extensions = null);
