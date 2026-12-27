namespace SpaceBattle.Lib;

public class SoftStopCommand(IServerThread thread, IExceptionFactory exceptions)
    : StopThreadCommand(thread, exceptions, new SoftStopStrategy(), "SoftStop");
