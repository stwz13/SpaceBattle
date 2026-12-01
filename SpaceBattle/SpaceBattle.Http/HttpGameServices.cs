using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed record HttpGameServices(IPlayerTokenValidator Tokens,
    Func<PlayerIdentity, IMessageReceiver> Receiver, Func<string, string, Task> Transfer);
