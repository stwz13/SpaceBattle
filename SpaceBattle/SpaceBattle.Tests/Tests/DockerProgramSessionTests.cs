using System.Collections.Concurrent;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class DockerProgramSessionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly DockerProgramSettings Settings = new("docker", 1, Timeout, Timeout, Timeout, 128, 8, 32, 1, 65534, 65534);
    private static readonly ProgramContainerLaunch Launch = new("language", "runtime", ["-c", "bootstrap"]);
    private static readonly PlayerProgramLimits Limits = new(65536, 1024, 8);
    private static readonly ProgramTurn Turn = new("duel", "p1");

    [Fact]
    public async Task Each_Player_And_Game_Reuses_Only_Its_Own_Container()
    {
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings);
        foreach (var (game, player) in new[] { ("first", "p1"), ("first", "p2"), ("second", "p1") })
        {
            await using var session = sandbox.Open(Launch, game, player);
            Assert.Throws<ProgramSandboxUnavailableException>(() => sandbox.Open(Launch, game, player));
            foreach (var index in Enumerable.Range(0, 3))
            {
                var turn = new ProgramTurn(game, player);
                turn.Data["round"] = JsonSerializer.SerializeToElement(index);
                Assert.Equal("null", await session.Run("frozen", turn, default));
            }
            await session.DisposeAsync();
        }
        var names = docker.Calls.Where(call => call.Stage == "create").Select(call =>
            call.Args[Array.IndexOf(call.Args, "--name") + 1]).ToArray();
        Assert.Equal(3, names.Distinct().Count());
        Assert.Equal(names, docker.Calls.Where(call => call.Stage == "start").Select(call => call.Args[^1]));
        Assert.Equal(names, docker.Calls.Where(call => call.Stage == "rm").Select(call => call.Args[^1]));
        var turns = docker.Calls.Where(call => call.Stage == "run").ToArray();
        Assert.Equal(Enumerable.Range(0, 9).Select(value => value % 3), turns.Select(call =>
            JsonSerializer.Deserialize<JsonElement>(call.Input).GetProperty("turn").GetProperty("round").GetInt32()));
        Assert.All(turns, call =>
        {
            Assert.Contains("65534:65534", call.Args);
            Assert.Equal(Limits.OutputBytes, call.Limit);
            Assert.Equal("frozen", JsonSerializer.Deserialize<JsonElement>(call.Input).GetProperty("source").GetString());
        });
        Assert.Equal(9, docker.Calls.Count(call => call.Stage == "clean"));
        Assert.All(docker.Calls.Where(call => call.Stage == "clean"), call =>
        {
            var shellScript = call.Args[^1];
            Assert.Contains("\n", shellScript);
            Assert.DoesNotContain("\r", shellScript);
        });
        Assert.All(docker.Calls.Where(call => call.Stage == "create"), call =>
        {
            foreach (var flag in new[] { "--network=none", "--ipc=none", "--read-only", "--cap-drop=ALL",
                "--cap-add=DAC_OVERRIDE", "--cap-add=FOWNER",
                "--security-opt=no-new-privileges", "--no-healthcheck", "--memory=128m", "--pids-limit=32" })
                Assert.Contains(flag, call.Args);
        });
    }

    [Theory]
    [InlineData("create")]
    [InlineData("start")]
    [InlineData("volume")]
    [InlineData("run")]
    [InlineData("clean")]
    [InlineData("utf8")]
    [InlineData("client")]
    public async Task A_Faulted_Turn_Is_Replaced_After_Removal(string fault)
    {
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings);
        await using var session = sandbox.Open(Launch, "duel", "p1");
        docker.Handle = (call, _) =>
        {
            if (call.Stage == "run" && fault == "utf8") throw new DecoderFallbackException();
            if (call.Stage == "run" && fault == "client") throw new Win32Exception();
            if (call.Stage == "image" && fault == "volume") return Task.FromResult((0, "1"));
            return Task.FromResult(call.Stage == fault ? (1, "") : Success(call));
        };
        var error = await Record.ExceptionAsync(() => session.Run("source", Turn, default));
        if (fault is "run" or "utf8") Assert.IsType<PlayerProgramException>(error);
        else Assert.IsType<ProgramSandboxUnavailableException>(error);
        Assert.Equal(fault == "volume" ? "image" : "rm", docker.Calls.Last().Stage);
        docker.Handle = (call, _) => Task.FromResult(Success(call));
        Assert.Equal("null", await session.Run("source", Turn, default));
        Assert.Equal(fault == "volume" ? 1 : 2, docker.Calls.Count(call => call.Stage == "create"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Timeout_Or_Cancellation_Stops_The_Executing_Program(bool cancel)
    {
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings with { ExecutionTimeout = TimeSpan.FromMilliseconds(200) });
        await using var session = sandbox.Open(Launch, "duel", "p1");
        using var request = new CancellationTokenSource();
        docker.Handle = async (call, token) =>
        {
            if (call.Stage == "run")
            {
                if (cancel) request.Cancel();
                await Task.Delay(System.Threading.Timeout.Infinite, token);
            }
            return Success(call);
        };
        var run = session.Run("code", Turn, request.Token);
        if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        else await Assert.ThrowsAsync<PlayerProgramException>(() => run);
        Assert.Equal("rm", docker.Calls.Last().Stage);
    }

    [Fact]
    public async Task Rejected_Create_Confirms_Absence_And_Recovers()
    {
        var docker = new Docker { CreateError = "Error response from daemon: invalid configuration" };
        using var sandbox = CreateSandbox(docker, Settings);
        await using var player = sandbox.Open(Launch, "duel", "p1");
        docker.Handle = (call, _) => Task.FromResult(call.Stage is "create" or "rm" ? (1, "") : Success(call));

        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => player.Run("source", Turn, default));
        Assert.Equal(new[] { "image", "create", "rm", "container" }, docker.Calls.Select(call => call.Stage));

        docker.Handle = (call, _) => Task.FromResult(Success(call));
        Assert.Equal("null", await player.Run("source", Turn, default));
    }

    [Fact]
    public async Task Missing_Create_Acknowledgement_Requires_Positive_Removal_Before_Reuse()
    {
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings);
        await using var session = sandbox.Open(Launch, "duel", "p1");
        docker.Handle = (call, _) =>
        {
            if (call.Stage == "create") throw new OperationCanceledException();
            return Task.FromResult(call.Stage == "rm" ? (1, "") : Success(call));
        };
        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => session.Run("old", Turn, default));
        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => session.Run("new", Turn, default));
        Assert.Equal(new[] { "image", "create", "rm", "rm" }, docker.Calls.Select(call => call.Stage));
        // Only this player is quarantined. No bot process could have started in the missing container.
        docker.Handle = (call, _) => Task.FromResult(call.Stage == "rm" ? (1, "") : Success(call));
        await using var other = sandbox.Open(Launch, "duel", "p2");
        Assert.Equal("null", await other.Run("source", new ProgramTurn("duel", "p2"), default));
        docker.Handle = (call, _) => Task.FromResult(Success(call));
        var previousCalls = docker.Calls.Count;
        Assert.Equal("null", await session.Run("new", Turn, default));
        Assert.Equal(new[] { "rm", "image", "create" }, docker.Calls.Skip(previousCalls).Take(3).Select(call => call.Stage));
    }

    [Fact]
    public async Task Removal_Is_Retried_And_Confirmed_When_The_Container_Disappears()
    {
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings);
        var session = sandbox.Open(Launch, "duel", "p1");
        await session.Run("source", Turn, default);
        var listed = "container-id";
        var responses = new Dictionary<string, Func<(int, string)>>
        {
            ["rm"] = () => (1, ""),
            ["container"] = () => (0, listed)
        };
        docker.Handle = (call, _) => Task.FromResult(responses.GetValueOrDefault(call.Stage)?.Invoke() ?? Success(call));
        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => session.DisposeAsync().AsTask());
        Assert.Throws<ProgramSandboxUnavailableException>(() => sandbox.Open(Launch, "duel", "p1"));
        listed = "";
        await session.DisposeAsync();
        await using var next = sandbox.Open(Launch, "duel", "p1");
        Assert.Equal(2, docker.Calls.Count(call => call.Stage == "container"));
    }

    [Fact]
    public async Task Idle_Sessions_Share_The_Manual_Run_Limit_And_Shutdown_Drains_An_In_Flight_Create()
    {
        var docker = new Docker();
        using var host = new DockerProgramSessionHost();
        await host.StartAsync(default);
        using var sandbox = CreateSandbox(docker, Settings, host);
        var idle = sandbox.Open(Launch, "other", "p1");
        await idle.Run("frozen", new ProgramTurn("other", "p1"), default);
        var active = sandbox.Open(Launch, "duel", "p1");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        docker.Handle = async (call, token) =>
        {
            if (call.Stage == "create")
            {
                entered.SetResult();
                await release.Task.WaitAsync(token);
            }
            return Success(call);
        };
        var run = active.Run("source", Turn, default);
        await entered.Task.WaitAsync(Timeout);
        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => sandbox.Run(Launch, "manual", Turn, default));
        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => idle.Run("frozen", new ProgramTurn("other", "p1"), default));
        var stopping = host.StopAsync(default);
        Assert.False(stopping.IsCompleted);
        release.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        await stopping.WaitAsync(Timeout);
        Assert.Throws<ProgramSandboxUnavailableException>(() => sandbox.Open(Launch, "new", "p1"));
        Assert.Equal(2, docker.Calls.Count(call => call.Stage == "rm"));
        Assert.Single(docker.Calls, call => call.Stage == "start");
    }

    [Fact]
    public async Task Graceful_Stop_Retries_A_Transient_Removal_Failure()
    {
        using var host = new DockerProgramSessionHost();
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings, host);
        var session = sandbox.Open(Launch, "duel", "p1");
        await session.Run("code", Turn, default);
        var attempts = 0;
        docker.Handle = (call, _) => call.Stage == "rm" && ++attempts == 1
            ? throw new Win32Exception() : Task.FromResult(Success(call));
        await host.StopAsync(default).WaitAsync(Timeout);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task Closed_Sessions_Are_Reaped_After_A_Transient_Daemon_Outage()
    {
        using var host = new DockerProgramSessionHost();
        var docker = new Docker();
        using var sandbox = CreateSandbox(docker, Settings, host);
        await host.StartAsync(default);
        var session = sandbox.Open(Launch, "duel", "p1");
        await Assert.ThrowsAsync<ArgumentException>(() => session.Run("code", new ProgramTurn("wrong", "p1"), default));
        await session.Run("code", Turn, default);
        var attempts = 0;
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        docker.Handle = (call, _) =>
        {
            if (call.Stage == "rm")
            {
                if (Interlocked.Increment(ref attempts) < 3) throw new Win32Exception();
                recovered.TrySetResult();
            }
            return Task.FromResult(Success(call));
        };
        await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => session.DisposeAsync().AsTask());
        await recovered.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await session.DisposeAsync();
        await using var next = sandbox.Open(Launch, "duel", "p1");
        await host.StopAsync(default);
    }

    private static readonly Dictionary<string, string> Output = new()
    {
        ["image"] = "sha256:test-image",
        ["run"] = "null"
    };

    private static (int, string) Success(Call call) => (0, Output.GetValueOrDefault(call.Stage, ""));
    private sealed record Call(string[] Args, string Input, int Limit)
    {
        public string Stage => Args[0] == "exec" ? Args.Contains("--interactive") ? "run" : "clean" : Args[0];
    }
    private static DockerSessionProgramSandbox CreateSandbox(Docker docker, DockerProgramSettings settings,
        DockerProgramSessionHost? host = null) =>
        new(docker, settings, Limits, host ?? new DockerProgramSessionHost(),
            NullLogger<DockerSessionProgramSandbox>.Instance);

    private sealed class Docker : IProgramProcessDiagnostics
    {
        public ConcurrentQueue<Call> Calls { get; } = new();
        public string CreateError { get; init; } = "";
        public Func<Call, CancellationToken, Task<(int, string)>> Handle { get; set; } =
            (call, _) => Task.FromResult(Success(call));
        public Task<(int ExitCode, string Output)> Run(string executable, IEnumerable<string> arguments, string input,
            int outputLimit, CancellationToken cancellationToken)
        {
            var call = new Call(arguments.ToArray(), input, outputLimit);
            Calls.Enqueue(call);
            return Handle(call, cancellationToken);
        }

        public async Task<(int ExitCode, string Output, string Error)> RunWithError(string executable,
            IEnumerable<string> arguments, string input, int outputLimit, CancellationToken cancellationToken)
        {
            var args = arguments.ToArray();
            var (exitCode, output) = await Run(executable, args, input, outputLimit, cancellationToken);
            return (exitCode, output, args[0] == "create" ? CreateError : "");
        }
    }
}
