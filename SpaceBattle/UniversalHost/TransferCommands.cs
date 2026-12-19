using Adapters.Execution;
using Platform.Contracts;

internal sealed class TransferCommands(Instance instance, string subject)
{
    public void Register(ManagementCommands commands)
    {
        commands.Register("prepare", a => Console.WriteLine(Wire.Write(instance.Prepare(subject, Guid.Parse(a[0]), a[1]))));
        commands.Register("resume-transfer", a => instance.ResumeTransfer(subject, Guid.Parse(a[0])));
        commands.Register("take", a => instance.TakeOver(subject, Wire.Read<Move>(File.ReadAllText(a[0]))));
        commands.Register("cancel", a => instance.Cancel(subject, Guid.Parse(a[0])));
    }
}
