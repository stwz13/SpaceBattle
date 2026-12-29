using System.Text.Json.Serialization;

namespace Platform.Contracts;

[JsonConverter(typeof(WireCodeConverter<Failure>))]
public readonly record struct Failure(int Code) : IWireCode<Failure>
{
    public static readonly Failure InvalidInput = new(0);
    public static readonly Failure Forbidden = new(1);
    public static readonly Failure UnknownCommand = new(2);
    public static readonly Failure Conflict = new(3);
    public static readonly Failure Overloaded = new(4);
    public static readonly Failure Canceled = new(5);
    public static readonly Failure Internal = new(6);

    private static readonly Dictionary<Failure, string> Names = new()
    {
        [InvalidInput] = nameof(InvalidInput),
        [Forbidden] = nameof(Forbidden),
        [UnknownCommand] = nameof(UnknownCommand),
        [Conflict] = nameof(Conflict),
        [Overloaded] = nameof(Overloaded),
        [Canceled] = nameof(Canceled),
        [Internal] = nameof(Internal),
    };

    public bool IsValid => Names.ContainsKey(this);
    public bool RequiresQuarantine => this == Internal || this == Canceled;

    public static explicit operator Failure(int code) => new(code);
    public override string ToString() => Names.GetValueOrDefault(this) ?? Code.ToString();
}
