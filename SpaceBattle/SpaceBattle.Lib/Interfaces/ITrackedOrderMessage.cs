namespace SpaceBattle.Lib;

public interface ITrackedOrderMessage : IAuthenticatedMessage
{
    Guid OrderId { get; }
}
