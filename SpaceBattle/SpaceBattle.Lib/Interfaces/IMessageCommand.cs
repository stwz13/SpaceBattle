namespace SpaceBattle.Lib;

public interface IMessageCommand : ICommand
{
    IMessage Message { get; }
    IMessageCommand WithMessage(IMessage message);
}
