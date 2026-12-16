using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpMessageSubmission { IResult Receive(IMessageReceiver receiver, PlayerIdentity player, string text); }
