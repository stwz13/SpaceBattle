using Adapters.Execution;
using Platform.Contracts;

public sealed class TransferCommandsModule : IApplicationModule
{
    public string Id => "management.transfer";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IManagementCommand, PrepareCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, ResumeTransferCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, TakeCommand>(Lifetime.Process, multiple: true);
        registration.Provide<IManagementCommand, CancelCommand>(Lifetime.Process, multiple: true);
    }
}

public sealed class PrepareCommand : IManagementCommand
{
    public string Name => "prepare";
    public void Execute(ManagementContext context, string[] args) =>
        context.Output.WriteLine(Wire.Write(context.Instance.Prepare(context.Subject, Guid.Parse(args[0]), args[1])));
}

public sealed class ResumeTransferCommand : IManagementCommand
{
    public string Name => "resume-transfer";
    public void Execute(ManagementContext context, string[] args) =>
        context.Instance.ResumeTransfer(context.Subject, Guid.Parse(args[0]));
}

public sealed class TakeCommand : IManagementCommand
{
    public string Name => "take";
    public void Execute(ManagementContext context, string[] args) =>
        context.Instance.TakeOver(context.Subject, Wire.Read<Move>(File.ReadAllText(args[0])));
}

public sealed class CancelCommand : IManagementCommand
{
    public string Name => "cancel";
    public void Execute(ManagementContext context, string[] args) =>
        context.Instance.Cancel(context.Subject, Guid.Parse(args[0]));
}
