namespace SpaceBattle.Lib;

public interface INamedErrorAction
{
    string Name { get; }

    /// <summary>Returns true to handle the failure, or false to continue with the standard policy.</summary>
    bool Handle(NamedErrorContext context);
}
