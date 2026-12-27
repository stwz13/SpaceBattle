namespace Platform.Contracts;

public sealed class ErrorChain<T>(IEnumerable<IErrorMapper<T>> handlers) : IErrorMapper<T> where T : struct
{
    public T? Map(Exception error)
    {
        foreach (var handler in handlers)
            if (handler.Map(error) is { } result) return result;
        return null;
    }
}
