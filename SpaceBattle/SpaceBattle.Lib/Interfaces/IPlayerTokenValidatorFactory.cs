namespace SpaceBattle.Lib;

public interface IPlayerTokenValidatorFactory
{
    IPlayerTokenValidator Create(string issuer, string audience, string secret);
}
