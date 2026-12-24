using System.Text.Json;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProgramShipFieldTests
{
    [Fact]
    public void Fields_are_unique_and_only_read_after_authorization()
    {
        var fleet = new BattleShipKindClassifier(["Ship"]);
        var own = new TestGameItem();
        own.SetProperty("Kind", "Ship");
        own.SetProperty("Id", "a");
        var enemy = new TestGameItem();
        enemy.SetProperty("Kind", "Ship");
        var field = new Mock<IProgramShipField>(MockBehavior.Strict);
        field.SetupGet(x => x.Name).Returns("shield");
        field.Setup(x => x.Read(own)).Returns(JsonSerializer.SerializeToElement(12));
        var storage = new Mock<IGameItemStorage>();
        storage.Setup(s => s.GetSnapshot()).Returns(new IGameItem[] { own, enemy });
        var access = Mock.Of<IAuthorizationPolicy>(a => a.IsAllowed("p", FleetPermissions.ReadShipState, own) == true);
        var projection = new ProgramShipProjection(fleet, [field.Object]);
        var turn = BattlePresentation.ProgramTurn(new PlayerIdentity("p", "g", false), projection, storage.Object, access);
        var ship = Assert.Single(turn!["ships"]!.AsArray());
        Assert.Equal(12, ship!["shield"]!.GetValue<int>());
        Assert.Equal("a", ship["id"]!.GetValue<string>());
        Assert.Throws<ArgumentException>(() => new ProgramShipProjection(fleet, [field.Object, field.Object]));
        field.SetupGet(x => x.Name).Returns("ID");
        Assert.Throws<ArgumentException>(() => new ProgramShipProjection(fleet, [field.Object]));
    }
}
