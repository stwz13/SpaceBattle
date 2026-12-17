using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ProgramPackageBoundaryTests
{
    [Fact]
    public void Execution_Is_Optional_And_Has_No_Http_Or_Game_Dependency()
    {
        var runtime = typeof(IGamePlugin).Assembly;
        var programs = typeof(PlayerProgramService).Assembly;
        Assert.Equal("PlayerPrograms", programs.GetName().Name);
        Assert.DoesNotContain(runtime.GetReferencedAssemblies(), reference => reference.Name == programs.GetName().Name);
        Assert.DoesNotContain(typeof(SpaceBattle.Http.IHttpHostModule).Assembly.GetReferencedAssemblies(),
            reference => reference.Name == programs.GetName().Name);
        Assert.All(programs.GetReferencedAssemblies(), reference =>
            Assert.True(reference.Name == runtime.GetName().Name || reference.Name == "netstandard" ||
                reference.Name!.StartsWith("System.", StringComparison.Ordinal),
                reference.FullName));
        foreach (var name in new[] { "MemoryPlayerProgramStore", "PlayerProgramService", "PlayerProgramSessions",
                     "SessionProgramOrderFlow", "ProgramTurnReader", "ProgramGameComposition", "JsonProgramOrderReader",
                     "NamedProgramOrderMapper", "PlayerProgramGame", "ProgramOrderSender", "ReceiptPlayerProgramGame" })
        {
            Assert.Null(runtime.GetType("SpaceBattle.Lib." + name));
            Assert.NotNull(programs.GetType("SpaceBattle.Lib." + name));
        }
    }
}
