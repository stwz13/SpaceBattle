using Platform.Contracts;
using Platform.Loader;
using Platform.Runtime;
using SpaceBattle.Lib;

using var package = ApplicationPackage.Open(args[0], new PackageIdentity(args[1], args[2], args[3]));
var builder = new ProfileBuilder();
foreach (var module in package.Modules) builder.Add(module);
using var root = builder.Build().Start();
var id = package.Modules.Single().Id;
await using var instance = new SerialInstance<string, string>(root, id, "sample", new QueueScheduler(), 8);
var result = await instance.Execute(new CallContext(id, "sample", Guid.NewGuid(), "local"), "ready");
if (result != new Outcome<string>.Success("ready", 0)) throw new InvalidOperationException("Unexpected response.");
if (AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
    assembly.GetName().Name!.StartsWith("SpaceBattle.", StringComparison.Ordinal)))
    throw new InvalidOperationException("Unexpected game dependency.");
Console.WriteLine("Standalone application passed.");
