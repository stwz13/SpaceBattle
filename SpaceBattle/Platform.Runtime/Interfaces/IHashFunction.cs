namespace Platform.Runtime;

public interface IHashFunction
{
    ulong Hash(string key);
}
