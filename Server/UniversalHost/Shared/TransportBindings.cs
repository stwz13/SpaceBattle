using Platform.Contracts;
using Platform.Runtime;

public sealed class TransportBindings
{
    private readonly ILookup<string, TransportProfile> _profiles;
    private readonly Func<string, IEnumerable<IApplicationModule>> _load;

    public TransportBindings(SharedProfile profile, Func<string, IEnumerable<IApplicationModule>> load)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(load);
        _load = load;
        var targets = profile.Applications.Keys.Concat(profile.HostedInstances.Keys)
            .Concat(new[] { profile.Hosted }.OfType<string>().Select(_ => string.Empty))
            .ToDictionary(name => name, StringComparer.Ordinal);
        _profiles = profile.Transports.Values.ToLookup(entry => targets[entry.Target]);
    }

    public async Task Open(string name, IServerSession session, ResourceGroup owner)
    {
        var access = new SessionAccess(session.Stopping, session.ForInstance);
        foreach (var profile in _profiles[name])
        {
            access.Stopping.ThrowIfCancellationRequested();
            var builder = new ProfileBuilder();
            foreach (var module in _load(profile.Profile)) builder.Add(module);
            var scope = owner.Own(await builder.Build().StartAsync());
            var transport = scope.Get<ISessionTransport<SessionAccess>>();
            owner.Own(await transport.OpenAsync(access, profile.Arguments));
        }
    }
}
