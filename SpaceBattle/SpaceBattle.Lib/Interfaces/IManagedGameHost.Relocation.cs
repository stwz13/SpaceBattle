namespace SpaceBattle.Lib;

public partial interface IManagedGameHost
{
    void Relocate(IManagedGameHost replacement);

    Task RelocateAsync(IManagedGameHost replacement)
    {
        Relocate(replacement);
        return Task.CompletedTask;
    }
}
