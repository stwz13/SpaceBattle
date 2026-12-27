using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class ValidatedState(IApplication application, IStateCodec codec)
{
    public object Decode(string data) => codec.Decode(data, application.StateType);

    public string Encode(object candidate)
    {
        var encoded = codec.Encode(candidate);
        application.Validate(Decode(encoded));
        return encoded;
    }
}
