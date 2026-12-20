namespace Platform.Runtime;

public interface IExceptionFactory
{
    Exception InvalidOperation(string message);
}
