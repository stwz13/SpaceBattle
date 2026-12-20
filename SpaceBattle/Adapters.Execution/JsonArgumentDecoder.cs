using Platform.Contracts;

namespace Adapters.Execution;

public sealed class JsonArgumentDecoder : IArgumentDecoder
{
    public object Decode(string arguments, Type inputType) => Wire.Read(arguments, inputType);
}
