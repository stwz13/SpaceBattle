using System.Text.Json.Serialization;

namespace Platform.Contracts;

[JsonConverter(typeof(WireCodeConverter<Lifetime>))]
public readonly record struct Lifetime(int Code) : IWireCode<Lifetime>
{
    public static readonly Lifetime Process = new(0);
    public static readonly Lifetime Instance = new(1);
    public static readonly Lifetime Call = new(2);

    private static readonly Dictionary<Lifetime, string> Names = new()
    {
        [Process] = nameof(Process),
        [Instance] = nameof(Instance),
        [Call] = nameof(Call),
    };

    public bool IsValid => Names.ContainsKey(this);
    public bool CanOpen(Lifetime child) => child.Code == Code + 1 && child.IsValid;
    public bool CanDependOn(Lifetime dependency) => Code >= dependency.Code;

    public static explicit operator Lifetime(int code) => new(code);
    public override string ToString() => Names.GetValueOrDefault(this) ?? Code.ToString();
}
