using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class ValidatedState(IApplication application)
{
    public string Encode(object candidate)
    {
        var encoded = Wire.Write(candidate);
        application.Validate(Wire.Read(encoded, application.StateType));
        return encoded;
    }
}
