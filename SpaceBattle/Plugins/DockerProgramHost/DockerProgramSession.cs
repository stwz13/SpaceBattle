using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class DockerProgramSession(IProgramProcess process, DockerProgramSettings settings, IPlayerProgramLimits limits,
    SemaphoreSlim slots, ProgramContainerLaunch launch, string game, string player, ILogger logger, Action released)
    : IPlayerProgramSession
{
    // PID 1 is a trusted, single-threaded sleep with a different uid from the program. The verifier runs
    // in its own exec after the program exec exits. Any orphan (including a zombie) retires the container.
    private static readonly string CleanWorkspace = """
        set -eu
        for pid in /proc/[0-9]*; do
            case "$pid" in /proc/1|/proc/$$) ;; *) exit 1 ;; esac
        done
        for table in /proc/sysvipc/msg /proc/sysvipc/sem /proc/sysvipc/shm; do
            { read -r header && ! read -r object; } < "$table" || exit 1
        done
        find /tmp -xdev -depth -mindepth 1 -delete
        for dir in /tmp /dev/mqueue; do
            for entry in "$dir"/* "$dir"/.[!.]* "$dir"/..?*; do
                [ ! -e "$entry" ] && [ ! -L "$entry" ] || exit 1
            done
        done
        """.ReplaceLineEndings("\n");

    private readonly string _name = "spacebattle-program-" + Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _owned;
    private bool _holdsSlot;
    private bool _executionMayBeActive;
    private bool _unacknowledged;
    private bool _ready;
    private bool _released;
    public bool Closing => _stop.IsCancellationRequested;

    public async Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(turn);
        if (turn.GameId != game || turn.PlayerId != player)
            throw new ArgumentException("The turn belongs to a different program session.", nameof(turn));
        using var timeout = new CancellationTokenSource(settings.ExecutionTimeout);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token, timeout.Token);
        var token = deadline.Token;
        try
        {
            await _gate.WaitAsync(token);
            try
            {
                if (_owned && !_ready) await Remove();
                if (!_holdsSlot && !slots.Wait(0)) throw new ProgramSandboxUnavailableException("All program slots are in use.");
                _holdsSlot = true;
                try { return await RunTurn(source, turn, token, timeout.Token); }
                finally { if (!_executionMayBeActive) ReleaseSlot(); }
            }
            finally { _gate.Release(); }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !Closing)
        {
            throw new PlayerProgramException("The player program exceeded its time limit.");
        }
    }

    private async Task<string> RunTurn(string source, ProgramTurn turn, CancellationToken token, CancellationToken createDeadline)
    {
        try
        {
            if (!_ready) await Start(token, createDeadline);
            var packet = JsonSerializer.Serialize(new { source, turn }, JsonSerializerOptions.Web);
            _executionMayBeActive = true;
            var result = await process.Run(settings.Executable,
                ["exec", "--interactive", "--user", $"{settings.UserId}:{settings.GroupId}", "--workdir", "/tmp",
                 _name, launch.EntryPoint, .. launch.Arguments], packet, limits.OutputBytes, token);
            if (result.ExitCode != 0) throw new PlayerProgramException("The player program did not complete successfully.");
            await RequireSuccess(["exec", "--user", "0:0", _name, "/bin/sh", "-c", CleanWorkspace], token, "verify turn cleanup");
            _executionMayBeActive = false;
            token.ThrowIfCancellationRequested();
            return result.Output;
        }
        catch (Exception error)
        {
            _ready = false;
            await Remove();
            if (error is DecoderFallbackException) throw new PlayerProgramException("The player program must output UTF-8 JSON.");
            if (error is Win32Exception) throw new ProgramSandboxUnavailableException("The Docker client is unavailable.", error);
            throw;
        }
    }

    private async Task Start(CancellationToken token, CancellationToken createDeadline)
    {
        token.ThrowIfCancellationRequested();
        // Pin the inspected image so a tag change cannot introduce a writable image volume.
        var image = (await RequireSuccess(["image", "inspect", "--format",
            "{{if index .Config \"Volumes\"}}volume{{else}}{{.Id}}{{end}}", launch.Image], token)).Trim();
        if (!image.StartsWith("sha256:", StringComparison.Ordinal)) throw Failure("inspect image volumes");
        _owned = true;
        _unacknowledged = true;
        // Ownership is recorded before sending create. Cancellation of a turn must not discard its acknowledgement.
        var created = await RunCreate(
            ["create", "--name", _name, "--pull=never", "--platform=linux", "--network=none", "--ipc=none",
             "--read-only", "--tmpfs", $"/tmp:rw,noexec,nosuid,nodev,size={settings.TmpfsMiB}m,mode=1777",
             "--user=0:0", "--cap-drop=ALL", "--cap-add=DAC_OVERRIDE", "--cap-add=FOWNER",
             "--security-opt=no-new-privileges", "--no-healthcheck",
             $"--memory={settings.MemoryMiB}m", $"--memory-swap={settings.MemoryMiB}m",
             "--cpus", settings.Cpus.ToString(CultureInfo.InvariantCulture), $"--pids-limit={settings.ProcessLimit}",
             "--log-driver=none", "--entrypoint=/bin/sleep", image, "infinity"], createDeadline);
        _unacknowledged = created.ExitCode != 0
            && !created.Error.StartsWith("Error response from daemon:", StringComparison.Ordinal);
        token.ThrowIfCancellationRequested();
        if (created.ExitCode != 0) throw Failure("create");
        await RequireSuccess(["start", _name], token);
        _ready = true;
    }

    private async Task<(int ExitCode, string Output, string Error)> RunCreate(string[] arguments,
        CancellationToken cancellationToken)
    {
        if (process is IProgramProcessDiagnostics diagnostics)
            return await diagnostics.RunWithError(settings.Executable, arguments, "", 1024, cancellationToken);
        var (exitCode, output) = await process.Run(settings.Executable, arguments, "", 1024, cancellationToken);
        return (exitCode, output, "");
    }

    private async Task<string> RequireSuccess(string[] arguments, CancellationToken token, string? stage = null)
    {
        var result = await Control(arguments, token);
        if (result.ExitCode != 0) throw Failure(stage ?? arguments[0]);
        return result.Output;
    }

    private Task<(int ExitCode, string Output)> Control(string[] arguments, CancellationToken token) =>
        process.Run(settings.Executable, arguments, "", 1024, token);

    private ProgramSandboxUnavailableException Failure(string stage) =>
        new($"Docker {stage} failed for game '{game}', player '{player}'.");

    private async Task Remove()
    {
        if (!_owned) return;
        _ready = false;
        using var timeout = new CancellationTokenSource(settings.CleanupTimeout);
        try
        {
            var result = await Control(["rm", "--force", "--volumes", _name], timeout.Token);
            if (result.ExitCode != 0)
            {
                // An absent name cannot acknowledge an in-flight create on the daemon.
                if (_unacknowledged) throw Failure("rm (create unacknowledged)");
                var listed = await RequireSuccess(["container", "ls", "--all", "--quiet", "--filter", $"name=^/{_name}$"], timeout.Token);
                if (!string.IsNullOrWhiteSpace(listed)) throw Failure("rm");
            }
            _owned = false;
            _executionMayBeActive = false;
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Docker removal failed in {Game} for {Player}, container {Container}", game, player, _name);
            throw new ProgramSandboxUnavailableException("The program container could not be removed.", error);
        }
    }

    private void ReleaseSlot()
    {
        if (!_holdsSlot) return;
        _holdsSlot = false;
        slots.Release();
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _gate.WaitAsync();
        try
        {
            if (_released) return;
            await Remove();
            ReleaseSlot();
            _released = true;
            released();
        }
        finally { _gate.Release(); }
    }
}
