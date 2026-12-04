using System.Text.Json;
using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class PlayerAuthorizationTests
{
    [Fact]
    public void An_Authorized_Action_Requires_A_Denial_Behavior()
    {
        Assert.Throws<ArgumentNullException>("onDenied", () => new AuthorizedActionCommand(() => true,
            () => new CallbackCommand(() => { }), null!));
    }

    [Fact]
    public void An_Unauthenticated_Order_Is_Rejected_Before_Validation_Or_Execution()
    {
        var interpreter = new Mock<IMessageInterpreter>(MockBehavior.Strict);
        var rules = new Mock<IPlayerCommandRules>(MockBehavior.Strict);
        var owners = new Mock<IItemOwners>(MockBehavior.Strict);
        var command = new PlayerAuthorizationCommand(RuntimeFixture.Message("demo", 1), interpreter.Object, rules.Object, owners.Object);

        Assert.Throws<UnauthorizedAccessException>(command.Execute);

        interpreter.VerifyNoOtherCalls();
        rules.VerifyNoOtherCalls();
        owners.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_Permitted_Order_Without_Access_Rules_Is_Rejected_Before_Targeting()
    {
        var message = new AuthenticatedMessage(RuntimeFixture.Message("demo", 1), "p");
        var permissions = new Mock<IPlayerCommandPermissions>(MockBehavior.Strict);
        permissions.Setup(value => value.Check(message));
        var targets = new Mock<ITargetItemResolver>(MockBehavior.Strict);
        var items = new Mock<IPlayerItemPermissions>(MockBehavior.Strict);
        var rules = new PlayerCommandRules(permissions.Object, targets.Object, items.Object,
            new Dictionary<string, IReadOnlyList<IAccessRule>>());

        Assert.Throws<UnauthorizedAccessException>(() => rules.Validate(message, new ScopedItemOwners(() => new GameItemStorage())));

        permissions.Verify(value => value.Check(message), Times.Once());
        targets.VerifyNoOtherCalls();
        items.VerifyNoOtherCalls();
    }

    [Fact]
    public void Looking_Up_The_Owner_Of_An_Unknown_Item_Returns_No_Owner()
    {
        IItemOwners owners = new ScopedItemOwners(() => new GameItemStorage());

        Assert.Null(owners.OwnerOf("missing"));
    }
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"shipId":13}""")]
    [InlineData("""{"shipId":" "}""")]
    public void A_Command_Target_Requires_A_String_Identifier(string args)
    {
        ITargetItemResolver targets = new TargetItemResolver(new Dictionary<string, string> { ["Move"] = "shipId" });
        var message = new AuthenticatedMessage(new Message("match", "Move", JsonSerializer.Deserialize<JsonElement>(args)), "p1");
        Assert.Throws<MessageFormatException>(() => targets.Resolve(message));
    }

    [Fact]
    public void An_Unknown_Target_Rule_And_A_Disallowed_Command_Are_Rejected()
    {
        var args = JsonSerializer.SerializeToElement(new { id = "ship" });
        var message = new AuthenticatedMessage(new Message("match", "Move", args), "p1");
        ITargetItemResolver targets = new TargetItemResolver(new Dictionary<string, string>());
        IPlayerCommandPermissions permissions = new PlayerCommandPermissions(
            new Dictionary<string, IReadOnlySet<string>> { ["p1"] = new HashSet<string> { "Rotate" } });
        Assert.Throws<UnauthorizedAccessException>(() => targets.Resolve(message));
        Assert.Throws<UnauthorizedAccessException>(() => permissions.Check(message));
    }

    [Theory]
    [InlineData("p", "s", true)]
    [InlineData("other", "s", false)]
    [InlineData("p", "forbidden", false)]
    public async Task Only_The_Configured_Player_Can_Change_An_Owned_Item(string player, string itemId, bool allowed)
    {
        await using var fixture = new RuntimeFixture();
        AuthenticationTests.Configure(fixture);
        using (fixture.Scope.Enter())
        {
            RuntimeFixture.Register("Messages.Command.SetFuel", args =>
            {
                var message = (IMessage)args[0];
                return new SetPropertyCommand(Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage.Get(message.Args.GetProperty("id").GetString()!), "Fuel", 99);
            });
            new RegisterIoCDependencyPlayerAuthorization(new Dictionary<string, string> { ["SetFuel"] = "id" },
                new Dictionary<string, PlayerAccessOptions>
                {
                    ["p"] = new() { Commands = ["SetFuel"], Items = ["s"] },
                    ["other"] = new() { Commands = ["SetFuel"], Items = ["s"] }
                }).Execute();
        }
        var host = fixture.Runtime.Start("a");
        await host.Enqueue(() =>
        {
            foreach (var id in new[] { "s", "forbidden" })
                Ioc.Resolve<IGameItem>(ItemDependencies.Create, "Ship", id,
                    new[] { KeyValuePair.Create("Fuel", (object)1), KeyValuePair.Create("Owner", (object)"p") }.AsEnumerable());
        });
        host.Send(new AuthenticatedMessage(new Message("a", "SetFuel", JsonSerializer.SerializeToElement(new { id = itemId })), player));
        await host.Enqueue(() => Assert.Equal(allowed ? 99 : 1,
            Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage.Get(itemId).GetProperty("Fuel")));
        if (!allowed) Assert.IsType<UnauthorizedAccessException>(Assert.Single(fixture.Errors.Handled).Exception);
        else Assert.Empty(fixture.Errors.Handled);
    }

    [Fact]
    public void Creation_Cannot_Forge_Another_Players_Ownership()
    {
        var rules = new PlayerCommandRules(
            new PlayerCommandPermissions(new Dictionary<string, IReadOnlySet<string>> { ["p"] = new HashSet<string> { "CreateItem" } }),
            new TargetItemResolver(new Dictionary<string, string> { ["CreateItem"] = "id" }),
            new PlayerItemPermissions(new Dictionary<string, IReadOnlySet<string>> { ["p"] = new HashSet<string> { "s" } }),
            new Dictionary<string, IReadOnlyList<IAccessRule>> { ["CreateItem"] = new IAccessRule[] { new NewItemOwnerRule() } });
        var message = new AuthenticatedMessage(new Message("a", "CreateItem", JsonSerializer.SerializeToElement(new
        {
            id = "s",
            properties = new { Owner = new { type = "string", value = "other" } }
        })), "p");
        Assert.Throws<UnauthorizedAccessException>(() => rules.Validate(message, new ScopedItemOwners(() => new GameItemStorage())));
    }
}
