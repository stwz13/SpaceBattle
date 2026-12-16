namespace SpaceBattle.Http;

internal interface IOperatorTransferAccess
{
    IResult? Denial(HttpContext context);
}
