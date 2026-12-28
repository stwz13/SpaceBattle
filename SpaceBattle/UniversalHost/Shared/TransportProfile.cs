public sealed record TransportProfile(string Profile, string[] Arguments, string Target = "");
public sealed record HostedInstanceProfile(string Profile, string[] Arguments);
