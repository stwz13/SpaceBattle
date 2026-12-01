namespace SpaceBattle.Lib;

public sealed record AuthenticatedReceiverContext(PlayerIdentity Player,
    Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver> Create,
    Func<IMessage, PlayerIdentity, IMessage> Authenticate);
