using Adapters.Execution;
using Platform.Contracts;

public sealed class MaintenanceCommandsModule : IApplicationModule
{
    public string Id => "management.maintenance";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IManagementCommand, ResumeCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, DeliverCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, AssembliesCommand>(Lifetime.Process, multiple: true);
    }
}

public sealed class ResumeCommand : IManagementCommand
{
    public string Name => "resume";
    public void Execute(ManagementContext context, string[] args) =>
        context.Instance.Resume(context.Subject, Guid.Parse(args[0]));
}

public sealed class DeliverCommand : IManagementCommand
{
    public string Name => "deliver";
    public void Execute(ManagementContext context, string[] args)
    {
        if (!context.Access.Allows(context.Subject, Permission.Manage)) throw new Rejection(Failure.Forbidden);
        context.Instance.Deliver(new EventInbox(args[0]));
    }
}

public sealed class AssembliesCommand : IManagementCommand
{
    public string Name => "assemblies";
    public void Execute(ManagementContext context, string[] args) =>
        context.Output.WriteLine(Wire.Write(AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).Order().ToArray()));
}
