using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class MessageDecoratorRegistrationTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("wrong")]
    [InlineData("null")]
    [InlineData("extra")]
    public async Task Invalid_Decorator_Does_Not_Replace_Message_Interpreter(string invalidInput)
    {
        await using var fixture = new RuntimeFixture();
        var original = fixture.Resolve<IMessageInterpreter>("Messages.Interpreter");
        var cases = new Dictionary<string, object[]>
        {
            ["missing"] = [],
            ["null"] = [null!],
            ["extra"] = [42, 42],
            ["wrong"] = [42]
        };
        var arguments = cases[invalidInput];
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Messages.Decorate", arguments));
        Assert.Same(original, fixture.Resolve<IMessageInterpreter>("Messages.Interpreter"));
    }
}
