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
    private sealed class ProbeReceiver(IMessageReceiver inner, Action report) : IMessageReceiver
    {
        public void Receive(string text) { report(); inner.Receive(text); }
    }
}
