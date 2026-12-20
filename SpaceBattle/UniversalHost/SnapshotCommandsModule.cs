using Adapters.Execution;
using Platform.Contracts;

public sealed class SnapshotCommandsModule : IApplicationModule
{
    public string Id => "management.snapshot";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IManagementCommand, SaveCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, RestoreCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, MigrateCommand>(Lifetime.Process, multiple: true);
    }
}

public sealed class SaveCommand : IManagementCommand
{
    public string Name => "save";
    public void Execute(ManagementContext context, string[] args) =>
        context.Snapshots.Save(args[0], context.Instance.Export(context.Subject), context.Codec);
}

public sealed class RestoreCommand : IManagementCommand
{
    public string Name => "restore";
    public void Execute(ManagementContext context, string[] args) =>
        context.Instance.Restore(context.Subject, context.Snapshots.Read(args[0], context.Codec));
}

public sealed class MigrateCommand : IManagementCommand
{
    public string Name => "migrate-v1";
    public void Execute(ManagementContext context, string[] args)
    {
        if (!context.Access.Allows(context.Subject, Permission.Manage) || !context.Access.Allows(context.Subject, Permission.Export))
            throw new Rejection(Failure.Forbidden);
        var legacy = Checkpoints.Read(args[0], context.Codec);
        context.Instance.ValidateSnapshot(context.Subject, legacy);
        context.Snapshots.Save(args[1], legacy, context.Codec, createOnly: true);
    }
}
