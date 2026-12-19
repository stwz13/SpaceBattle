using Adapters.Execution;
using Platform.Contracts;

internal sealed class MaintenanceCommands(Instance instance, string subject, IAccess access)
{
    public void Register(ManagementCommands commands)
    {
        commands.Register("resume", a => instance.Resume(subject, Guid.Parse(a[0])));
        commands.Register("deliver", Deliver);
        commands.Register("assemblies", _ => Console.WriteLine(Wire.Write(AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetName().Name).Order().ToArray())));
    }

    private void Deliver(string[] args)
    {
        if (!access.Allows(subject, Permission.Manage)) throw new Rejection(Failure.Forbidden);
        instance.Deliver(new EventInbox(args[0]));
    }
}
