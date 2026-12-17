using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

public interface IEncodedState<T> where T : class
{
    void Command(string name, Action<T, string, string> execute);
    void Project(Func<T, string, string> read);
    void Snapshot(string section, Func<T, string> save, Action<T, string> restore);
}
