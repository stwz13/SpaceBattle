using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    private sealed class TestLanguage : IPlayerProgramLanguage
    {
        public string Name => "test-language";
        public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken) =>
            Task.FromResult("""{"id":"s1","action":"Rotation"}""");
    }
}
