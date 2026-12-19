using Adapters.Execution;
using Platform.Contracts;

internal sealed class SnapshotCommands(Instance instance, string subject, ModuleSnapshots snapshots,
    ICheckpointCodec codec, IAccess access)
{
    public void Register(ManagementCommands commands)
    {
        commands.Register("migrate-v1", Migrate);
        commands.Register("save", a => snapshots.Save(a[0], instance.Export(subject), codec));
        commands.Register("restore", a => instance.Restore(subject, snapshots.Read(a[0], codec)));
    }

    private void Migrate(string[] args)
    {
        if (!access.Allows(subject, Permission.Manage) || !access.Allows(subject, Permission.Export))
            throw new Rejection(Failure.Forbidden);
        var legacy = Checkpoints.Read(args[0], codec);
        instance.ValidateSnapshot(subject, legacy);
        snapshots.Save(args[1], legacy, codec, createOnly: true);
    }
}
