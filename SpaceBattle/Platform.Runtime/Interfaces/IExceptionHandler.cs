namespace Platform.Runtime;

public interface IExceptionHandler
{
    void Handle(ICommand command, Exception exception);
}
