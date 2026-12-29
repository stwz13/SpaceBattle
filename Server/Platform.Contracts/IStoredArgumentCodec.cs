namespace Platform.Contracts;

public interface IStoredArgumentCodec
{
    string Encode(object value);
    object Decode(string data, Type type);
}
