using Platform.Contracts;

namespace Platform.Runtime;

public static class ApplicationLauncher
{
    public static async Task<TSession> Start<TSession>(IApplicationInstance<TSession> application,
        IWorkerHost access, string[] arguments, ResourceGroup resources) where TSession : class, IServerSession
    {
        var session = await application.StartAsync(access, arguments);
        // A provider returning itself already belongs to the profile scope.
        return ReferenceEquals(application, session) ? session : resources.Own(session);
    }
}
