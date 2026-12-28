namespace Platform.Runtime;

public interface IServerThreadLoopFactory
{
    IServerThreadLoop Create(ICommandConsumer inbox, IScheduler scheduler, ICommandReceiver executor);
}
