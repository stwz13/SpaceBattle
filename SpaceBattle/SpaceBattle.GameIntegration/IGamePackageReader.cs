using System.Reflection;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

public interface IGamePackageReader
{
    GamePluginPackage Read(string name, string path, string? settings = null,
        Func<AssemblyName, Assembly?>? shared = null, bool validateOnly = false);
}
