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
    private sealed class ProbeTick(int marker, Action<string> report) : IBattleTickRule
    {
        public int Marker { get; private set; } = marker;
        public void Prepare(IReadOnlyCollection<IGameItem> items, TimeSpan elapsed) => report("prepare");
        public void Collide(WorldCollisionFrame frame) => report("collide");
        public void Complete(IReadOnlyCollection<IGameItem> items) { Marker = 18; report("complete"); }
    }
}
