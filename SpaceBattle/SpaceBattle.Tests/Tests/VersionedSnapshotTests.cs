using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class VersionedSnapshotTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Replacement_And_Repeat_Restore_Keep_Only_The_Current_Generation(bool file)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            ISnapshotReplacementStore store = file ? new FileSnapshotStore(path, new object()) : new MemorySnapshotStore(new());
            store.Save("stale", "{}");
            var section = new SnapshotSection("score", 2, true);
            var optional = new SnapshotSection("telemetry", 1, false);
            await using var source = new RuntimeFixture();
            var host = source.Runtime.Start("one");
            await host.Execute(() =>
            {
                section.RegisterSave(() => JsonValue.Create(3));
                optional.RegisterSave(() => JsonValue.Create("discard"));
            }).WaitAsync(Timeout);
            await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            Assert.Equal("one", Assert.Single(store.GameIds));
            foreach (var expected in new[] { 3, 4 })
            {
                await using var target = new RuntimeFixture();
                var score = 0;
                using (target.Scope.Enter())
                    section.RegisterRestore((version, data) =>
                    {
                        Assert.Equal(2, version);
                        return new CallbackCommand(() =>
                        {
                            score = data.GetValue<int>();
                            section.RegisterSave(() => JsonValue.Create(score));
                        });
                    });
                await target.Runtime.Restore(store).WaitAsync(Timeout);
                Assert.Equal(expected, score);
                await Assert.Single(target.Runtime.Games).Enqueue(() => score++).WaitAsync(Timeout);
                await target.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
                Assert.DoesNotContain("telemetry", store.Load("one"));
            }
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Unknown_Required_Or_Damaged_Section_Rejects_Before_Publication(int version, bool required)
    {
        await using var target = new RuntimeFixture();
        var store = new MemorySnapshotStore(new());
        store.Save("one", $$$"""
            {"gameId":"one","items":[],"commands":[],"extensions":{
              "$section:absent":{"version":{{{version}}},"required":{{{required.ToString().ToLowerInvariant()}}},"data":42}
            }}
            """);
        var failure = await Assert.ThrowsAsync<FormatException>(() => target.Runtime.Restore(store).WaitAsync(Timeout));
        Assert.Contains("absent", failure.Message);
        Assert.Empty(target.Runtime.Games);
    }

    [Fact]
    public void Encoding_Failure_Preserves_The_Previous_File_And_Retry_Works()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var format = new PrefixedFormat();
        var store = new FileSnapshotStore(path, new object(), format);
        try
        {
            store.Save("one", "before");
            Assert.StartsWith("set:", File.ReadAllText(path));
            format.Fail = true;
            Assert.Throws<IOException>(() => store.Save("one", "bad"));
            Assert.Equal("before", store.Load("one"));
            format.Fail = false;
            store.Save("one", "after");
            Assert.Equal("after", store.Load("one"));
        }
        finally { File.Delete(path); }
    }

    private sealed class PrefixedFormat : ISnapshotSetFormat
    {
        private readonly JsonSnapshotSetFormat _json = new();
        public bool Fail { get; set; }
        public string Encode(IReadOnlyDictionary<string, string> snapshots) =>
            Fail ? throw new IOException() : "set:" + _json.Encode(snapshots);
        public IReadOnlyDictionary<string, string> Decode(string document) => _json.Decode(document[4..]);
    }
}
