using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class RoundProgramOrderDispatcher(IMessageInterpreter interpreter, IProgramOrderMapper mapper)
{
    private readonly IMessageInterpreter _interpreter = interpreter ?? throw new ArgumentNullException(nameof(interpreter));

    public bool Dispatch(PlayerIdentity player, ProgramOrder? order)
    {
        if (order is null) return false;
        var message = mapper.Map(player, order).For(player);
        _interpreter.Interpret(new AuthenticatedMessage(message, player.PlayerId)).Execute();
        return true;
    }
}
