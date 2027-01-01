using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task Forwarded_Orders_Map_The_Receiver_Error_To_A_Peer_Response(HttpStatusCode expected)
    {
        var runtime = new Mock<IGameRuntime>();
        var failures = new Dictionary<HttpStatusCode, Exception>
        {
            [HttpStatusCode.ServiceUnavailable] = new ServerOverloadedException("inbox full"),
            [HttpStatusCode.Forbidden] = new UnauthorizedAccessException("not permitted"),
            [HttpStatusCode.BadGateway] = new IOException("forwarding failed")
        };
        runtime.Setup(value => value.Send(It.IsAny<IMessage>())).Throws(failures[expected]);
        var server = Mock.Of<IBattleApplication>(value => value.Runtime == runtime.Object);
        await using var target = new Host("other", configure: services => services.AddShared(server));
        using var client = PeerClient(target);

        using var response = await client.PostAsJsonAsync(Internal + "/messages", new
        {
            gameId = "demo", command = "CreateItem", args = new { }
        });

        Assert.Equal(expected, response.StatusCode);
        runtime.Verify(value => value.Send(It.Is<IMessage>(message => message.GameId == "demo")), Times.Once());
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("   ", false)]
    [InlineData("""{"gameId":"","items":[],"commands":[]}""", false)]
    public async Task Invalid_Preparations_Are_Rejected_Without_Invoking_The_Runtime(string snapshot, bool emptySession)
    {
        var runtime = new Mock<IGameRuntime>(MockBehavior.Strict);
        var server = Mock.Of<IBattleApplication>(value => value.Runtime == runtime.Object);
        await using var target = new Host("other", configure: services => services.AddShared(server));
        using var client = PeerClient(target);
        var id = emptySession ? Guid.Empty : Guid.NewGuid();

        using var response = await client.PutAsJsonAsync($"{Internal}/{id:D}", new { snapshot });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        runtime.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Concurrent_Preparations_Abort_Only_The_Arrival_That_Loses_The_Reservation()
    {
        var winner = new Mock<IGameArrival>();
        var duplicate = new Mock<IGameArrival>();
        var firstArrival = new TaskCompletionSource<IGameArrival>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondArrival = new TaskCompletionSource<IGameArrival>(TaskCreationOptions.RunContinuationsAsynchronously);
        var bothEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var runtime = new Mock<IGameRuntime>();
        runtime.Setup(value => value.Receive(It.IsAny<string>())).Returns(() =>
        {
            if (Interlocked.Increment(ref calls) == 1) return firstArrival.Task;
            bothEntered.SetResult();
            return secondArrival.Task;
        });
        var server = Mock.Of<IBattleApplication>(value => value.Runtime == runtime.Object);
        await using var target = new Host("other", configure: services => services.AddShared(server));
        using var client = PeerClient(target);
        const string snapshot = """{"gameId":"demo","items":[],"commands":[]}""";
        var route = $"{Internal}/{Guid.NewGuid():D}";
        var first = client.PutAsJsonAsync(route, new { snapshot });
        var second = client.PutAsJsonAsync(route, new { snapshot });

        try
        {
            await bothEntered.Task.WaitAsync(Timeout);
            firstArrival.SetResult(winner.Object);
            await Task.WhenAny(first, second).WaitAsync(Timeout);
        }
        finally
        {
            firstArrival.TrySetResult(winner.Object);
            secondArrival.TrySetResult(duplicate.Object);
        }

        using var firstResponse = await first.WaitAsync(Timeout);
        using var secondResponse = await second.WaitAsync(Timeout);
        Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.BadRequest },
            new[] { firstResponse.StatusCode, secondResponse.StatusCode }.Order());
        duplicate.Verify(value => value.Abort(), Times.Once());
        winner.Verify(value => value.Abort(), Times.Never());
        using var committed = await client.PutAsJsonAsync(route + "/commit", Array.Empty<object>());
        Assert.Equal(HttpStatusCode.NoContent, committed.StatusCode);
        winner.Verify(value => value.Commit(It.Is<IReadOnlyCollection<IMessage>>(messages => messages.Count == 0)), Times.Once());
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Gone)]
    [InlineData(true, HttpStatusCode.NoContent)]
    public async Task Receiver_Retains_The_Committed_Outcome_If_Activation_Throws(bool committed, HttpStatusCode expected)
    {
        var arrival = new Mock<IGameArrival>();
        arrival.SetupGet(value => value.IsCommitted).Returns(committed);
        arrival.Setup(value => value.Commit(It.IsAny<IReadOnlyCollection<IMessage>>()))
            .Throws(new InvalidOperationException("destination failed during activation"));
        var runtime = new Mock<IGameRuntime>();
        runtime.Setup(value => value.Receive(It.IsAny<string>())).ReturnsAsync(arrival.Object);
        var server = new Mock<IBattleApplication>();
        server.SetupGet(value => value.Runtime).Returns(runtime.Object);

        await using var target = new Host("other", configure: services => services.AddShared(server.Object));
        using var client = PeerClient(target);
        const string snapshot = """{"gameId":"demo","items":[],"commands":[]}""";
        var route = $"{Internal}/{Guid.NewGuid():D}";
        using var prepared = await client.PutAsJsonAsync(route, new { snapshot });
        Assert.Equal(HttpStatusCode.Created, prepared.StatusCode);

        using var duplicate = await client.PutAsJsonAsync(route, new { snapshot });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        using var invalid = await client.PutAsJsonAsync(route + "/commit", new object?[] { null });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var result = await client.PutAsJsonAsync(route + "/commit", Array.Empty<object>());
        using var repeat = await client.PutAsJsonAsync(route + "/commit", Array.Empty<object>());
        Assert.Equal(expected, result.StatusCode);
        Assert.Equal(expected, repeat.StatusCode);
        arrival.Verify(value => value.Commit(It.IsAny<IReadOnlyCollection<IMessage>>()), Times.Once());
        arrival.Verify(value => value.Abort(), committed ? Times.Never() : Times.Once());
        runtime.Verify(value => value.Receive(snapshot), Times.Once());

        using var forgotten = await client.DeleteAsync(route);
        Assert.Equal(HttpStatusCode.NoContent, forgotten.StatusCode);
        using var gone = await client.PutAsJsonAsync(route + "/abort", new { });
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unanswered_Commit_Freezes_Source_Until_Retry_Resolves_Ownership(bool activated)
    {
        await using var target = new Host("other");
        var attempts = 0;
        var preparations = 0;
        var prepared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proceed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            async (request, response) =>
            {
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    Interlocked.Increment(ref preparations);
                    prepared.TrySetResult();
                    await proceed.Task.WaitAsync(Timeout);
                }
                if (activated && request.RequestUri!.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal)
                    && Interlocked.Increment(ref attempts) <= 3)
                {
                    response.Dispose();
                    throw new HttpRequestException("Commit acknowledgement lost.");
                }
                return response;
            }, request => !activated && request.RequestUri!.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal)
                ? Interlocked.Increment(ref attempts) <= 3 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.BadRequest
                : null));
        using var client = source.CreateClient();
        var original = (IManagedGameHost)source.Runtime.Find("demo");
        var transfer = StartTransfer(client);
        try
        {
            await prepared.Task.WaitAsync(Timeout);
            await CreateShip(client, "in-transit", 23);
        }
        finally { proceed.TrySetResult(); }
        using var failed = await transfer.WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.Equal(3, attempts);
        Assert.Equal(MovingHostPhase.Instance, original.State);
        Assert.Throws<ServerOverloadedException>(() => original.Send(RuntimeFixture.Message("demo", 1)));
        Assert.False(source.Runtime.Remove("demo"));
        await Assert.ThrowsAsync<ServerOverloadedException>(() => original.Resume().WaitAsync(Timeout));
        Assert.Throws<ServerOverloadedException>(() => { _ = original.Execute(() => { }); });
        Assert.Throws<ServerOverloadedException>(() => { _ = original.ActivateAsync([]); });
        IWorkerCapacity capacity = source.Services.GetRequiredService<WorkerHost>();
        var count = source.Runtime.Server.ThreadCount;
        await Assert.ThrowsAsync<ServerOverloadedException>(() => capacity.Rebalance().WaitAsync(Timeout));
        Assert.Throws<ServerOverloadedException>(() => capacity.AddWorker());
        Assert.Equal(count, source.Runtime.Server.ThreadCount);
        await Assert.ThrowsAsync<ServerOverloadedException>(() =>
            source.Runtime.SnapshotAndStop(new MemorySnapshotStore(new())).WaitAsync(Timeout));
        await Assert.ThrowsAsync<InvalidOperationException>(() => original.CancelTransfer().WaitAsync(Timeout));
        await Assert.ThrowsAsync<TransferConflictException>(() =>
            source.Runtime.Transfer("demo", Moq.Mock.Of<IRemoteServer>()).WaitAsync(Timeout));
        using var retry = await StartTransfer(client).WaitAsync(Timeout);
        Assert.Equal(activated ? HttpStatusCode.NoContent : HttpStatusCode.BadGateway, retry.StatusCode);
        Assert.Equal(1, preparations);
        Assert.Equal(activated ? MovedHostPhase.Instance : RunningHostPhase.Instance, original.State);
        Assert.Equal(activated, target.Runtime.Games.Any(game => game.Id == "demo"));
        var owner = activated ? (IManagedGameHost)target.Runtime.Find("demo") : original;
        await owner.Enqueue(() => Assert.Equal(23, Fuel("in-transit"))).WaitAsync(Timeout);
    }

    [Fact]
    public async Task Sender_Retries_Commit_After_A_Temporary_Peer_Failure()
    {
        await using var target = new Host("other");
        var commits = 0;
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            (_, response) => Task.FromResult(response),
            request => request.RequestUri!.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal)
                && Interlocked.Increment(ref commits) == 1 ? HttpStatusCode.ServiceUnavailable : null));
        using var client = source.CreateClient();

        using var transfer = await StartTransfer(client).WaitAsync(Timeout);

        Assert.Equal(HttpStatusCode.NoContent, transfer.StatusCode);
        Assert.Equal(2, commits);
        Assert.Contains(target.Runtime.Games, game => game.Id == "demo");
    }

    [Fact]
    public async Task Definitively_Expired_Commit_Restores_The_Source_Without_Retrying()
    {
        await using var target = new Host("other");
        var commits = 0;
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            (_, response) => Task.FromResult(response),
            request =>
            {
                if (!request.RequestUri!.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal)) return null;
                Interlocked.Increment(ref commits);
                return HttpStatusCode.Gone;
            }));
        using var client = source.CreateClient();
        await CreateShip(client, "retained", 17);
        var original = Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo"));

        using var response = await StartTransfer(client).WaitAsync(Timeout);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(1, commits);
        Assert.Equal(RunningHostPhase.Instance, original.State);
        Assert.DoesNotContain(target.Runtime.Games, game => game.Id == "demo");
        await original.Enqueue(() => Assert.Equal(17, Fuel("retained"))).WaitAsync(Timeout);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, typeof(UnauthorizedAccessException))]
    [InlineData(HttpStatusCode.UnprocessableEntity, typeof(IOException))]
    public async Task Remote_Orders_Surface_Peer_Errors(HttpStatusCode status, Type errorType)
    {
        await using var source = new Host("demo", () => new PeerHandler(new HttpClientHandler(),
            (_, response) => Task.FromResult(response), _ => status));
        using var client = source.CreateClient();
        var remote = source.Services.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>()["target"];

        var error = Record.Exception(() => remote.Send(RuntimeFixture.Message("demo", 1)));

        Assert.IsType(errorType, error);
    }

    [Theory]
    [InlineData("127.0.0.1", HttpStatusCode.NotFound)]
    [InlineData("192.0.2.1", HttpStatusCode.Unauthorized)]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    public async Task Unencrypted_Peer_Requests_Require_A_Loopback_Address(string? address, HttpStatusCode expected)
    {
        await using var target = new Host("other");
        using var client = target.CreateClient();

        var response = await target.Server.SendAsync(context =>
        {
            context.Request.Scheme = "http";
            context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
            context.Request.Method = "PUT";
            context.Request.Path = $"{Internal}/{Guid.NewGuid():D}/abort";
            context.Request.Headers.Authorization = $"Bearer {SharedKey}";
        });

        Assert.Equal((int)expected, response.Response.StatusCode);
    }

    [Fact]
    public async Task Losing_The_Session_Cleanup_Request_Does_Not_Undo_A_Confirmed_Transfer()
    {
        await using var target = new Host("other");
        var dropped = 0;
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            (_, response) => Task.FromResult(response), request =>
            {
                if (request.Method != HttpMethod.Delete) return null;
                Interlocked.Increment(ref dropped);
                throw new HttpRequestException("session cleanup request was lost");
            }));
        using var client = source.CreateClient();

        using var transfer = await StartTransfer(client).WaitAsync(Timeout);

        Assert.Equal(HttpStatusCode.NoContent, transfer.StatusCode);
        Assert.Equal(1, dropped);
        Assert.Equal(MovedHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo")).State);
        Assert.Equal(RunningHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("demo")).State);
    }

    [Fact]
    public async Task Sender_Recognizes_A_Confirmed_Arrival_After_A_Rejected_Commit_Response()
    {
        await using var target = new Host("other");
        var aborts = 0;
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(), (request, response) =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/abort", StringComparison.Ordinal))
                Interlocked.Increment(ref aborts);
            if (!request.RequestUri.AbsolutePath.EndsWith("/commit", StringComparison.Ordinal))
                return Task.FromResult(response);
            response.Dispose();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
        }));
        using var client = source.CreateClient();

        using var transfer = await StartTransfer(client).WaitAsync(Timeout);

        Assert.Equal(HttpStatusCode.NoContent, transfer.StatusCode);
        Assert.Equal(1, aborts);
        Assert.Contains(target.Runtime.Games, game => game.Id == "demo");
        Assert.Equal(MovedHostPhase.Instance, Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo")).State);
    }
}
