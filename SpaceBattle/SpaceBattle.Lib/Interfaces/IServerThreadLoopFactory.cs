namespace SpaceBattle.Lib;

public interface IServerThreadLoopFactory
{
    IServerThreadLoop Create(ICommandConsumer inbox, IScheduler scheduler, ICommandReceiver executor);
}
