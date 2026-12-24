using Platform.Contracts;
using HttpServer = SpaceBattle.Http.Program;

namespace Applications.SpaceBattle;

public sealed class SpaceBattleServer : IHostedApplication
{
    public void Run(string[] arguments) =>
        HttpServer.Main(["--applicationName", typeof(HttpServer).Assembly.GetName().Name!, .. arguments]);
}
