namespace SpaceBattle.Lib;

public sealed partial class BattleExtensionRegistration
{
    internal IPlayerTokenValidator? TokenValidator { get; private set; }

    public void UseTokenValidator(IPlayerTokenValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        if (TokenValidator is not null) throw new InvalidOperationException("A token validator is already registered.");
        TokenValidator = validator;
    }
}
