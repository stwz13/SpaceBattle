using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed record BattleArchiveAccess(IBattleResultStore? Store);
