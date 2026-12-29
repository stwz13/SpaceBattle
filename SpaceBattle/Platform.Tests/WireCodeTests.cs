using System.Text.Json;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class WireCodeTests
{
    [Fact]
    public void Numeric_contracts_preserve_codes_and_diagnostics()
    {
        Check(Failure.Internal, "6", "Internal");
        Check(Permission.Transfer, "5", "Transfer");
        Check(Lifetime.Call, "2", "Call");
        Check(new Failure(99), "99", "99");
        Check(new Permission(99), "99", "99");
        Check(new Lifetime(99), "99", "99");
        Assert.False(new Failure(99).IsValid);
        Assert.False(Lifetime.Call.CanOpen(new Lifetime(3)));
        Assert.False(Lifetime.Process.CanOpen(Lifetime.Call));
    }

    private static void Check<T>(T value, string json, string label) where T : struct, IWireCode<T>
    {
        Assert.Equal(json, JsonSerializer.Serialize(value));
        Assert.Equal(value, JsonSerializer.Deserialize<T>(json));
        Assert.Equal(label, value.ToString());
    }
}
