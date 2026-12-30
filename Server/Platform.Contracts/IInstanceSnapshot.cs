namespace Platform.Contracts;

public interface IInstanceSnapshot
{
    Task SaveAsync(string path);
}
