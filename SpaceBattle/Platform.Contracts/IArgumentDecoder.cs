namespace Platform.Contracts;

/// <summary>Converts external arguments to the operation's declared input type.
/// Invalid arguments must be rejected with Failure.InvalidInput.
/// The journal stores the decoded value in its canonical format independently of this decoder.</summary>
public interface IArgumentDecoder
{
    object Decode(string arguments, Type inputType);
}
