using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpMessageAdmission
{
    IResult? Receive(PlayerIdentity player, string text);
}
