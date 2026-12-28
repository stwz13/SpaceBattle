namespace Platform.Contracts;

public interface IRequestSession : IServerSession
{
    Task<Reply> Invoke(Request request);
}
