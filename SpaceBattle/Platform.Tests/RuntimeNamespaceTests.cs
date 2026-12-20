namespace Platform.Tests;

public sealed class RuntimeNamespaceTests
{
    [Fact]
    public void Runtime_exports_only_neutral_names()
    {
        Assert.All(typeof(SerialInstance<,>).Assembly.GetExportedTypes(), type =>
            Assert.True(type.Namespace == "Platform.Runtime", type.FullName));
    }
}
