using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ModuleSnapshotTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    private sealed class Step(int from) : ISectionMigration
    {
        public int From => from;
        public bool Fail { get; set; }
        public JsonNode Upgrade(JsonNode source)
        {
            source["value"] = source["value"]!.GetValue<int>() + 1;
            return Fail ? throw new IOException("step failed") : source;
        }
    }

    private sealed class Score(PluginProfile profile) : IVersionedGamePlugin
    {
        public PluginProfile Profile => profile;
        public int Value { get; private set; } = 7;

        public void Configure(IGamePluginRegistration registration) =>
            registration.RegisterSnapshotSection("score", _ => new JsonObject { ["value"] = Value },
                (_, node) => Value = node["value"]!.GetValue<int>());
    }

    private static PluginProfile Profile(int version = 1, params ISectionMigration[] steps) => new()
    {
        Sections = [new PluginSectionSchema("score", version, true, node => node["value"] != null, steps)]
    };

    private static GamePluginPackage Install(RuntimeFixture fixture, Score plugin)
    {
        var package = GamePluginPackage.Prepare("points", [plugin]);
        using var scope = fixture.Scope.Enter();
        RegisterIoCDependencyGamePlugins.RegisterRestore(_ => package);
        return package;
    }

    private static async Task<MemorySnapshotStore> Save()
    {
        var store = new MemorySnapshotStore(new());
        await using var source = new RuntimeFixture();
        var package = Install(source, new Score(Profile()));
        await source.Runtime.Start("game").Enqueue(() => RegisterIoCDependencyGamePlugins.Activate(package)).WaitAsync(Limit);
        await source.Runtime.SnapshotAndStop(store).WaitAsync(Limit);
        return store;
    }

    [Fact]
    public async Task Empty_extensions_need_no_module_manifest_or_package_loader()
    {
        var store = await Save();
        var doc = JsonNode.Parse(store.Load("game"))!;
        doc["extensions"] = new JsonObject();
        store.Save("game", doc.ToJsonString());
        await using var target = new RuntimeFixture();
        using (target.Scope.Enter())
            RegisterIoCDependencyGamePlugins.RegisterRestore(_ => throw new InvalidOperationException("No packages expected"));

        await target.Runtime.Restore(store).WaitAsync(Limit);
        Assert.Equal("game", Assert.Single(target.Runtime.Games).Id);
    }

    [Fact]
    public async Task Rules_without_a_plugin_selection_are_rejected_before_publication()
    {
        var store = await Save();
        var doc = JsonNode.Parse(store.Load("game"))!;
        doc["extensions"] = new JsonObject { ["actionRules"] = new JsonObject() };
        store.Save("game", doc.ToJsonString());
        await using var target = new RuntimeFixture();
        var error = await Assert.ThrowsAsync<FormatException>(() => target.Runtime.Restore(store).WaitAsync(Limit));
        Assert.Contains("rule library", error.Message);
        Assert.Empty(target.Runtime.Games);
    }

    [Fact]
    public async Task Retry_and_repeat_restore_upgrade_once()
    {
        var store = await Save();
        var doc = JsonNode.Parse(store.Load("game"))!;
        {
            doc["extensions"]!["moduleVersions"]!["active"]!["points"]!["sections"]!["old"] =
                new JsonObject { ["version"] = 1, ["required"] = false };
            doc["extensions"]!["pluginState"]!["old"] = 3;
        }
        var original = doc.ToJsonString();
        store.Save("game", original);
        var second = new Step(2) { Fail = true };
        var profile = Profile(3, new Step(1), second);
        await using var target = new RuntimeFixture();
        var plugin = new Score(profile);
        Install(target, plugin);
        await Assert.ThrowsAsync<IOException>(() => target.Runtime.Restore(store).WaitAsync(Limit));
        Assert.Empty(target.Runtime.Games);
        Assert.Equal(original, store.Load("game"));
        second.Fail = false;
        await target.Runtime.Restore(store).WaitAsync(Limit);
        await Assert.Single(target.Runtime.Games).Enqueue(() => Assert.Equal(9, plugin.Value)).WaitAsync(Limit);
        await target.Runtime.SnapshotAndStop(store).WaitAsync(Limit);
        await using var next = new RuntimeFixture();
        var restored = new Score(profile);
        Install(next, restored);
        await next.Runtime.Restore(store).WaitAsync(Limit);
        await Assert.Single(next.Runtime.Games).Enqueue(() => Assert.Equal(9, restored.Value)).WaitAsync(Limit);
    }

    [Theory]
    [InlineData("contract")]
    [InlineData("rules")]
    [InlineData("requires")]
    [InlineData("dependencies")]
    [InlineData("missing")]
    [InlineData("unknown")]
    [InlineData("future")]
    [InlineData("format")]
    [InlineData("missing-format")]
    [InlineData("wrong-package")]
    [InlineData("absent")]
    [InlineData("metadata")]
    [InlineData("list")]
    [InlineData("missing-group")]
    [InlineData("missing-entry")]
    [InlineData("missing-sections")]
    [InlineData("missing-version")]
    [InlineData("missing-required")]
    [InlineData("null-section")]
    [InlineData("undeclared-state")]
    [InlineData("missing-schema")]
    [InlineData("missing-required-state")]
    [InlineData("null-name")]
    [InlineData("duplicate-owner")]
    public async Task Invalid_manifest_is_rejected_before_publication(string field)
    {
        var store = await Save();
        var doc = JsonNode.Parse(store.Load("game"))!;
        var manifest = doc["extensions"]!["moduleVersions"]!;
        var entry = manifest["active"]!["points"]!;
        var sections = entry["sections"]!.AsObject();
        var score = sections["score"]!.AsObject();
        var changes = new Dictionary<string, Action>
        {
            ["wrong-package"] = () => doc["extensions"]!["gamePlugins"] = new JsonArray("other"),
            ["missing-format"] = () => manifest.AsObject().Remove("format"),
            ["missing"] = () => doc["extensions"]!.AsObject().Remove("pluginState"),
            ["unknown"] = () => sections["absent"] = score.DeepClone(),
            ["future"] = () => score["version"] = 2,
            ["metadata"] = () => score["version"] = 0,
            ["absent"] = () => doc["extensions"]!.AsObject().Remove("moduleVersions"),
            ["format"] = () => manifest["format"] = 2,
            ["list"] = () => manifest["active"] = new JsonObject(),
            ["missing-group"] = () => manifest.AsObject().Remove("active"),
            ["missing-entry"] = () => manifest["active"]!["points"] = null,
            ["missing-sections"] = () => entry.AsObject().Remove("sections"),
            ["missing-version"] = () => score.Remove("version"),
            ["missing-required"] = () => score.Remove("required"),
            ["null-section"] = () => sections["score"] = null,
            ["undeclared-state"] = () => doc["extensions"]!["pluginState"]!["other"] = 1,
            ["missing-schema"] = () => sections.Remove("score"),
            ["missing-required-state"] = () =>
            {
                score["required"] = false;
                doc["extensions"]!["pluginState"]!.AsObject().Remove("score");
            },
            ["duplicate-owner"] = () =>
            {
                var packages = doc["extensions"]!["gamePlugins"]!.AsArray();
                packages.Add("points");
                manifest["active"]!["other"] = new JsonObject();
            },
            ["null-name"] = () => doc["extensions"]!["gamePlugins"] = new JsonArray((JsonNode?)null)
        };
        var change = changes.GetValueOrDefault(field) ?? (() => entry[field] = 2);
        change();
        store.Save("game", doc.ToJsonString());
        await using var target = new RuntimeFixture();
        Install(target, new Score(Profile()));
        await Assert.ThrowsAsync<FormatException>(() => target.Runtime.Restore(store).WaitAsync(Limit));
        Assert.Empty(target.Runtime.Games);
    }

    [Fact]
    public async Task Incompatible_transfer_keeps_source_running()
    {
        await using var source = new RuntimeFixture();
        await using var target = new RuntimeFixture();
        GameTransferTests.Configure(source);
        GameTransferTests.Configure(target);
        var package = Install(source, new Score(Profile()));
        Install(target, new Score(Profile() with { Contract = 2 }));
        var game = source.Runtime.Start("game");
        await game.Enqueue(() => RegisterIoCDependencyGamePlugins.Activate(package)).WaitAsync(Limit);
        var error = await Assert.ThrowsAsync<FormatException>(() => source.Runtime.Transfer("game", target.Runtime).WaitAsync(Limit));
        Assert.Contains("contract", error.Message);
        Assert.Empty(target.Runtime.Games);
        Assert.Equal(RunningHostPhase.Instance, game.State);
        await game.Enqueue(() => Assert.Equal("points",
            Assert.Single(RegisterIoCDependencyGamePlugins.ReadConfiguration().Packages))).WaitAsync(Limit);
    }

    [Fact]
    public async Task Missing_capability_blocks_activation()
    {
        await using var source = new RuntimeFixture();
        var package = Install(source, new Score(Profile() with { Requires = ["grid"] }));
        await source.Runtime.Start("game").Enqueue(() =>
            Assert.Throws<InvalidOperationException>(() => RegisterIoCDependencyGamePlugins.Activate(package))).WaitAsync(Limit);
    }

    [Fact]
    public void Invalid_schema_or_result_is_rejected()
    {
        Assert.Throws<ArgumentNullException>("valid", () => new PluginSectionSchema("score", 1, true, null!));
        Assert.Throws<ArgumentException>(() => Profile(2, new Step(0)));
        Assert.Throws<FormatException>(() => Profile(2, new EmptyMigration()).Sections[0].Read(1, new JsonObject()));
        Assert.Throws<ArgumentException>(() => Profile(3, new Step(1)));
        Assert.Throws<ArgumentException>(() => Profile(2, new Step(1), new Step(1)));
        Assert.Throws<ArgumentException>(() => Profile(2, new Step(2)));
        Assert.Throws<FormatException>(() => Profile().Sections[0].Read(1, new JsonObject()));
        Assert.Throws<FormatException>(() => Profile(3).Sections[0].Read(1, new JsonObject()));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("points", [new Score(Profile() with { Contract = 0 })]));
        Assert.Throws<ArgumentException>(() => GamePluginPackage.Prepare("points", [new Score(new PluginProfile
        {
            Sections = [new PluginSectionSchema("missing", 1, true, _ => true)]
        })]));
    }

    private sealed class EmptyMigration : ISectionMigration
    {
        public int From => 1;
        public JsonNode Upgrade(JsonNode source) => null!;
    }
}
