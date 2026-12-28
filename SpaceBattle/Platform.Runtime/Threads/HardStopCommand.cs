namespace Platform.Runtime;

public class HardStopCommand(IServerThread thread, IExceptionFactory exceptions)
    : StopThreadCommand(thread, exceptions, new HardStopStrategy(), "HardStop");
