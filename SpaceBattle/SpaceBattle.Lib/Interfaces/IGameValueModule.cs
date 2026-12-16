namespace SpaceBattle.Lib;

public interface IGameValueModule
{
    IEnumerable<Type> Views { get; }
    IEnumerable<IGameObjectRuleValue> RuleValues { get; }
    void Register(IValueCodecRegistry codecs);
}
