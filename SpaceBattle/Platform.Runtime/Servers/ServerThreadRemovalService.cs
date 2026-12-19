namespace Platform.Runtime;

public sealed class ServerThreadRemovalService(Func<IServerThread, ICommand> softStop) : IServerThreadRemovalExecutor
{
    private readonly Func<IServerThread, ICommand> _softStop = softStop ?? throw new ArgumentNullException(nameof(softStop));

    public async Task Remove(IServerThreadMembership members, string id, Func<IServerThread, Task> evacuate)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(evacuate);
        var member = members.BeginRemoval(id);
        try
        {
            try { await evacuate(member.Thread).ConfigureAwait(false); }
            catch { members.RollbackRemoval(member); throw; }
            member.Thread.Add(_softStop(member.Thread));
            await member.Completion!.ConfigureAwait(false);
            members.CompleteRemoval(member);
        }
        finally { members.EndRemoval(); }
    }
}
