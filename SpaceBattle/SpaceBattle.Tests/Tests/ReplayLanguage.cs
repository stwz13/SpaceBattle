using System.Threading.Channels;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ReplayLanguage : IPlayerProgramLanguage
{
    private readonly Channel<TaskCompletionSource<string>> _requests = Channel.CreateUnbounded<TaskCompletionSource<string>>();
    public string Name => "session-test";

    public ValueTask<TaskCompletionSource<string>> Next(CancellationToken token) => _requests.Reader.ReadAsync(token);

    public async Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
    {
        if (turn.PlayerId == "p2") return "null";
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await _requests.Writer.WriteAsync(reply, cancellationToken);
        return await reply.Task.WaitAsync(cancellationToken);
    }
}
