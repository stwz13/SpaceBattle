using System.Diagnostics;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class ProgramProcessLaunchTests
{
    [Fact]
    public async Task Missing_process_handle_reports_the_launch_failure_without_opening_streams()
    {
        ProcessStartInfo? request = null;
        IProgramProcess runner = new ProgramProcess(TimeSpan.FromSeconds(1), info =>
        {
            request = info;
            return null;
        });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runner.Run("client", ["run", "two words"], "", 100, CancellationToken.None));
        Assert.Contains("could not start", error.Message);
        Assert.NotNull(request);
        Assert.False(request.UseShellExecute);
        Assert.Equal("client", request.FileName);
        Assert.Equal(new[] { "run", "two words" }, request.ArgumentList);
    }
}
