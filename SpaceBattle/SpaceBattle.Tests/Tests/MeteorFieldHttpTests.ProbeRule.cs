using System.Net;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class MeteorFieldHttpTests
{
    private sealed class ProbeRule(ProbeState state, Action<string> observe) : IBattleTickRule
    {
        public ProbeState State { get; } = state;
        public void Prepare(IReadOnlyCollection<IGameItem> items, TimeSpan elapsed) => observe("prepare");
        public void Collide(WorldCollisionFrame frame) => observe("collide");
        public void Complete(IReadOnlyCollection<IGameItem> items) => observe("complete");
    }
}
