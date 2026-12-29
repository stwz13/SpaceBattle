using System.Text.Json.Serialization;

namespace Platform.Contracts;

[JsonConverter(typeof(WireCodeConverter<Permission>))]
public readonly record struct Permission(int Code) : IWireCode<Permission>
{
    public static readonly Permission Execute = new(0);
    public static readonly Permission View = new(1);
    public static readonly Permission Result = new(2);
    public static readonly Permission Manage = new(3);
    public static readonly Permission Export = new(4);
    public static readonly Permission Transfer = new(5);

    private static readonly Dictionary<Permission, string> Names = new()
    {
        [Execute] = nameof(Execute),
        [View] = nameof(View),
        [Result] = nameof(Result),
        [Manage] = nameof(Manage),
        [Export] = nameof(Export),
        [Transfer] = nameof(Transfer),
    };

    public static explicit operator Permission(int code) => new(code);
    public override string ToString() => Names.GetValueOrDefault(this) ?? Code.ToString();
}
