using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Plugins.BattlePlayback;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class BattleHistoryBranchTests
{
    private sealed record Rounds(bool IsTurnDriven, long Number) : IBattleRounds;

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Capture_ignores_absent_frames_and_distinguishes_turn_boundaries(bool turnDriven, int count)
    {
        var recording = new BattleHistory().Open("game", ["player"]);
        BattleRecordingPlugin.CaptureFrame(recording, null, new Rounds(turnDriven, 0));
        Assert.Empty(Read(recording, 0).GetProperty("frames").EnumerateArray());
        BattleRecordingPlugin.CaptureFrame(recording, new JsonObject(), new Rounds(turnDriven, 1));
        BattleRecordingPlugin.CaptureFrame(recording, new JsonObject(), new Rounds(turnDriven, 2));
        Assert.Equal(count, Read(recording, 0).GetProperty("frames").GetArrayLength());
    }

    [Fact]
    public void Replacing_An_Existing_Game_Does_Not_Evict_A_Different_Recording()
    {
        var history = new BattleHistory();
        var original = history.Open("old", ["player"]);
        for (var index = 1; index < 12; index++)
            history.Open($"game-{index}", ["player"]);

        var replacement = history.Open("game-5", ["another"]);
        Assert.Same(original, history.Find("old"));
        Assert.Same(replacement, history.Find("game-5"));
        Assert.True(replacement.Allows("another"));
        Assert.False(replacement.Allows("player"));

        history.Open("new", ["player"]);
        Assert.Null(history.Find("old"));
    }

    [Fact]
    public void Duplicate_And_Oversized_Frames_Leave_The_Playback_Cursor_Unchanged()
    {
        var recording = new BattleHistory().Open("game", []);
        Assert.Empty(Read(recording, 0).GetProperty("frames").EnumerateArray());
        var started = recording.LastUpdate;

        recording.Add(new JsonObject { ["x"] = 1 }, 1);
        recording.Add(new JsonObject { ["x"] = 1 }, 1);
        recording.Add(new JsonObject { ["x"] = 2 }, 1);
        recording.Add(new JsonObject { ["x"] = 2 }, 2);
        recording.Add(new JsonObject { ["x"] = new string('x', 5 * 1024 * 1024) }, 2);

        Assert.True(recording.LastUpdate >= started);
        var frames = Read(recording, 0).GetProperty("frames").EnumerateArray().ToArray();
        Assert.Equal([1L, 2L, 3L], frames.Select(frame => frame.GetProperty("Step").GetInt64()));
        Assert.True(frames[0].GetProperty("At").GetInt64() < frames[1].GetProperty("At").GetInt64());
        Assert.True(frames[1].GetProperty("At").GetInt64() < frames[2].GetProperty("At").GetInt64());
    }

    [Fact]
    public void Playback_Reports_Truncation_When_The_Frame_Or_Byte_Limit_Evicts_History()
    {
        var history = new BattleHistory();
        var frameLimited = history.Open("frame-limit", []);
        for (var index = 0; index <= 1200; index++)
            frameLimited.Add(new JsonObject { ["n"] = index });

        var frameHistory = Read(frameLimited, 0);
        Assert.True(frameHistory.GetProperty("truncated").GetBoolean());
        Assert.Equal(1200, frameHistory.GetProperty("frames").GetArrayLength());
        Assert.False(Read(frameLimited, 1).GetProperty("truncated").GetBoolean());

        var byteLimited = history.Open("byte-limit", []);
        var payload = new string('x', 3 * 1024 * 1024);
        byteLimited.Add(new JsonObject { ["data"] = payload }, 1);
        byteLimited.Add(new JsonObject { ["data"] = payload }, 2);
        var byteHistory = Read(byteLimited, 0);
        Assert.True(byteHistory.GetProperty("truncated").GetBoolean());
        Assert.Equal(2, Assert.Single(byteHistory.GetProperty("frames").EnumerateArray()).GetProperty("Step").GetInt32());
    }

    private static JsonElement Read(BattleHistory.Recording recording, long after) =>
        JsonSerializer.SerializeToElement(recording.Read(after));
}
