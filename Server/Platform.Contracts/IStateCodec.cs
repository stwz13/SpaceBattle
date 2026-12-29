namespace Platform.Contracts;

public interface IStateCodec
{
    string Encode(object value);
    object Decode(string data, Type type);
}
