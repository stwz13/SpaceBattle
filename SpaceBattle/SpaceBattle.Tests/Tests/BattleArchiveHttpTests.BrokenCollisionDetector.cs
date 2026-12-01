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
    private sealed class BrokenCollisionDetector : IProjectileCollisionDetector
    {
        public IEnumerable<ProjectileContact> FindContacts(
            MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
            throw new InvalidOperationException("Test collision failure.");

        public IGameItem? FirstHit(MovementSegment projectile, IEnumerable<(IGameItem Item, MovementSegment Path)> targets) =>
            throw new InvalidOperationException("Test collision failure.");
    }
}
