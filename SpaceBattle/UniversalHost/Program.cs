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
    switch (args[3])
    {
        case "migrate-v1":
            if (!access.Allows(subject, Permission.Manage) || !access.Allows(subject, Permission.Export))
                throw new Rejection(Failure.Forbidden);
            if (File.Exists(args[5])) throw new IOException("Destination exists.");
            var legacy = Checkpoints.Read(args[4], codec);
            instance.ValidateSnapshot(subject, legacy);
            snapshots.Save(args[5], legacy, codec);
            break;
        case "prepare": Console.WriteLine(Wire.Write(instance.Prepare(subject, Guid.Parse(args[4]), args[5]))); break;
        case "resume-transfer": instance.ResumeTransfer(subject, Guid.Parse(args[4])); break;
        case "take": instance.TakeOver(subject, Wire.Read<Move>(File.ReadAllText(args[4]))); break;
        case "cancel": instance.Cancel(subject, Guid.Parse(args[4])); break;
        case "save": snapshots.Save(args[4], instance.Export(subject), codec); break;
        case "restore": instance.Restore(subject, snapshots.Read(args[4], codec)); break;
        case "resume": instance.Resume(subject, Guid.Parse(args[4])); break;
        case "deliver":
            if (!access.Allows(subject, Permission.Manage)) throw new Rejection(Failure.Forbidden);
            instance.Deliver(new EventInbox(args[4]));
            break;
        case "assemblies":
            Console.WriteLine(Wire.Write(AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).Order().ToArray()));
            break;
        default: throw new ArgumentException("Unknown management operation.");
    }
    return;
}
instance.Recover();
while (Console.ReadLine() is { } line)
{
    try { Console.WriteLine(Wire.Write(await instance.Invoke(subject, Wire.Read<Request>(line)))); }
    catch (System.Text.Json.JsonException) { Console.WriteLine(Wire.Write(new Reply(Guid.NewGuid(), 0, Error: Failure.InvalidInput))); }
}

public record Installation(PackageIdentity Application, string Tenant, string Instance, Owner Owner, PackageIdentity? Extensions = null);
