namespace Platform.Runtime;

public class SoftStopCommand(IServerThread thread, IExceptionFactory exceptions)
    : StopThreadCommand(thread, exceptions, new SoftStopStrategy(), "SoftStop");
