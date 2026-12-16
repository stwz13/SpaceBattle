using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed record ContainerLanguageSettings(string Name, string Image, string EntryPoint,
    string Bootstrap, string[] Arguments);
