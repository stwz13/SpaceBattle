namespace Platform.Contracts;

public sealed class ErrorMapping<TException, T>(Func<TException, T> convert) : IErrorMapper<T>
    where TException : Exception where T : struct
{
    public T? Map(Exception error) => error is TException matched ? convert(matched) : null;
}
