namespace Platform.Runtime;

internal interface IWorkState
{
    bool Running => false;
    bool Canceled => false;
    IWorkState Start() => throw new InvalidOperationException("Application already started or closed.");
    bool Allows(bool continuation, int pending) => false;
    IWorkState Drain() => new DrainingWork();
}
