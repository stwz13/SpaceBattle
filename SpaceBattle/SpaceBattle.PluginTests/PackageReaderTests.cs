using SpaceBattle.Modules;

namespace SpaceBattle.PluginTests;

public sealed class PackageReaderTests
{
    [Fact]
    public void Failed_validation_allows_a_clean_retry()
    {
        IGamePackageReader reader = new GamePackageReader();
        var path = Path.Combine(AppContext.BaseDirectory, "TestPlugins", "LampProbe.dll");
        Assert.Throws<FormatException>(() => reader.Read("lamp", path, "{", validateOnly: true));
        Assert.Throws<FormatException>(() => reader.Read("lamp", typeof(GamePackageReader).Assembly.Location, validateOnly: true));
        Assert.Equal("lamp", reader.Read("lamp", path).Name);
    }
}
