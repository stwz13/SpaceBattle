using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ServerOptionsBuilderTests
{
    [Fact]
    public void Builds_are_isolated_from_seed_draft_and_each_other()
    {
        var seed = new ServerOptions { World = { Games = ["demo"] } };
        ServerOptions? draft = null;
        var builder = new ServerOptionsBuilder(seed)
            .Configure(profile => draft = profile)
            .Configure(profile => profile.Transfers.BufferCapacity++);
        seed.World.Games[0] = "changed";
        var first = builder.Build();
        draft!.World.Games[0] = "leaked";
        Assert.Equal("demo", Assert.Single(first.World.Games));
        first.Transfers.BufferCapacity = 99;
        Assert.Equal(seed.Transfers.BufferCapacity + 1, builder.Build().Transfers.BufferCapacity);
    }

    [Fact]
    public void Failed_step_does_not_pollute_next_build()
    {
        var fail = true;
        var builder = new ServerOptionsBuilder().Configure(profile =>
        {
            if (fail) profile.Transfers.BufferCapacity = 0;
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Build());
        fail = false;
        Assert.True(builder.Build().Transfers.BufferCapacity > 0);
        Assert.Throws<ArgumentNullException>(() => builder.Configure(null!));
        Assert.Throws<ArgumentNullException>(() => new ServerOptionsBuilder(null!));
    }

    [Fact]
    public void Plugin_settings_decorate_independent_sections()
    {
        var source = new ModuleSettings<string>("probe", "value");
        var settings = new JwtOptions { Secret = "sample" }.AsSettings(source);
        Assert.Equal("value", settings.Read<string>("PROBE"));
        Assert.Null(settings.Read<string>("Jwt"));
        Assert.Equal("sample", settings.Read<JwtOptions>("jwt")!.Secret);
        Assert.DoesNotContain(typeof(ServerOptions).GetProperties(),
            property => property.Name.StartsWith("Jwt", StringComparison.Ordinal));
    }
}
