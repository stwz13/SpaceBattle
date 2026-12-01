using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private sealed class ProbeExtension : IServerExtension, IBattleExecutionPolicy, IGameIdAdmission
    {
        private readonly ConcurrentDictionary<string, byte> _phases = new();
        private int _fault, _received, _recovered;
        public int Received => Volatile.Read(ref _received);
        public int Recovered => Volatile.Read(ref _recovered);
        public bool Installed { get; private set; }
        public int? RestoredMarker { get; set; }
        public TaskCompletionSource PhasesReady { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<BattleOutcome> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<string> Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Configure(ServerExtensionRegistration registration)
        {
            registration.AddOptions(options => options.Games = [Closed]);
            registration.AddAdmission(this);
            registration.AfterCommands(_ => Installed = true);
            registration.UseBattleExecution(this);
            registration.DecorateBattleExecution(inner => new ReleaseOnCompletion(inner, registration.NotifyGameReleased));
            registration.OnGameReleased(id => Released.TrySetResult(id));
            registration.DecorateReceiver((_, receiver) => new ProbeReceiver(receiver, () => Interlocked.Increment(ref _received)));
            registration.DecorateRecovery((_, recovery) => new ProbeRecovery(recovery, () => Interlocked.Increment(ref _recovered)));
        }

        public string? Denial(string gameId) => gameId == Closed ? "Denied by test extension" : null;
        public void FaultNextTick() => Interlocked.Exchange(ref _fault, 1);

        public void ObservePhase(string phase)
        {
            _phases.TryAdd(phase, 0);
            if (_phases.Count == 3) PhasesReady.TrySetResult();
        }

        public ICommandReceiver Protect(ICommandReceiver receiver, string gameId, BattleOperation operation, Action onFailure) =>
            operation == BattleOperation.Movement ? receiver : new CommandReceiver(command => receiver.Receive(new CallbackCommand(() =>
            {
                if (Interlocked.Exchange(ref _fault, 0) == 1) onFailure();
                else command.Execute();
            })));

        public void Complete(IManagedGameHost host, BattleOutcome outcome)
        {
            Finished.TrySetResult(outcome);
        }
    }
}
