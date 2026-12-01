using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using App;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleArchiveHttpTests
{
    private sealed class UnavailableResultStore : IBattleResultStore
    {
        public TaskCompletionSource WriteAttempted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public BattleOutcome? Find(string gameId) => null;
        public void Save(string gameId, BattleOutcome result)
        {
            WriteAttempted.SetResult();
            throw new IOException("Test archive write failure.");
        }
    }
}
