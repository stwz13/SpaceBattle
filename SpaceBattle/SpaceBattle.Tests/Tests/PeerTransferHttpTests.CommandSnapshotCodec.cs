using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Fact]
    public async Task A_Registered_Command_Codec_Restores_A_Pending_Order_After_Transfer()
    {
        var targetCodec = new Mock<ICommandSnapshotCodec>();
        var sourceCodec = new Mock<ICommandSnapshotCodec>();
        await using var target = new Host("other", configure: services => UseWrappedCommandRecords(services, targetCodec));
        await using var source = new Host("demo", () => target.Server.CreateHandler(),
            configure: services => UseWrappedCommandRecords(services, sourceCodec));
        using var client = source.CreateClient();
        var sourceHost = Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo"));
        await sourceHost.Execute(() => sourceHost.Game.Paused = true).WaitAsync(Timeout);
        await CreateShip(client, "queued", 19);
        await sourceHost.Execute(() => Assert.Single(sourceHost.Game.Pending.OfType<IMessageCommand>())).WaitAsync(Timeout);

        using var transfer = await StartTransfer(client).WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, transfer.StatusCode);

        var restored = Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo"));
        await restored.Enqueue(() => Assert.Equal(19, Fuel("queued"))).WaitAsync(Timeout);
        sourceCodec.Verify(codec => codec.Write(It.IsAny<ICommand>()), Times.Once);
        targetCodec.Verify(codec => codec.Read(It.IsAny<JsonObject>()), Times.Once);
    }

    private static void UseWrappedCommandRecords(IServiceCollection services, Mock<ICommandSnapshotCodec> codec)
    {
        var extension = new Mock<IServerExtension>();
        extension.Setup(module => module.Configure(It.IsAny<ServerExtensionRegistration>()))
            .Callback((ServerExtensionRegistration registration) => registration.UseCommandSnapshotCodecFactory(
                serializers =>
                {
                    var inner = new CommandJsonSerializer(serializers);
                    codec.Setup(writer => writer.Write(It.IsAny<ICommand>()))
                        .Returns((ICommand command) => new JsonObject { ["record"] = inner.Write(command) });
                    codec.Setup(reader => reader.Read(It.IsAny<JsonObject>()))
                        .Returns((JsonObject node) => inner.Read(Assert.IsType<JsonObject>(node["record"])));
                    return codec.Object;
                }));
        services.AddShared(extension.Object);
    }
}
