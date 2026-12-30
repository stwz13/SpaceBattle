using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>Registered entry for applications exposing addressable request sessions.</summary>
public delegate Task<IRequestSession> StartRequestSession(ProfileScope scope, IWorkerHost host, string[] arguments);
