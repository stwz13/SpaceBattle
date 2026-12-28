namespace Platform.Contracts;

public interface IRequestSession : IServerSession
{
    Task<Reply> Invoke(Request request);
}

/// <summary>Package supplies its own IApplicationInstance returning an IRequestSession.</summary>
public interface IAddressedModule : IApplicationModule { }
