using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

internal sealed class PeerTransferKey(PeerTransferOptions options) : IPeerTransferKey
{
    private readonly byte[] _expected = Digest(options.SharedKey);

    public bool Accepts(string authorization)
    {
        const string bearer = "Bearer ";
        return options.SharedKey.Length > 0 && authorization.StartsWith(bearer, StringComparison.OrdinalIgnoreCase)
            && CryptographicOperations.FixedTimeEquals(_expected, Digest(authorization[bearer.Length..]));
    }

    private static byte[] Digest(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
