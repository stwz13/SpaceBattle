namespace Platform.Contracts;

public interface IErrorMapper<T> where T : struct
{
    /// <summary>Return null to defer. Do not mutate state or throw during classification.</summary>
    T? Map(Exception error);
}
