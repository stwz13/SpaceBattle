using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameQueueCapacityTests
{
    [Fact]
    public void Provided_queue_exposes_its_admission_policy_to_the_game()
    {
        var admission = Mock.Of<IGameAdmission>();
        IGameQueue queue = new CustomQueue(admission);
        var game = new Game("custom", queue, Mock.Of<IGameScope>(), Mock.Of<IQuantum>());
        var command = new CallbackCommand(() => { });

        game.Post(command);

        Assert.Same(admission, game.Admission);
        Assert.Same(command, Assert.Single(game.Pending));
    }

    private sealed class CustomQueue(IGameAdmission admission) : IGameQueue
    {
        private readonly Queue<Platform.Runtime.ICommand> _pending = new();
        public IGameAdmission Admission => admission;
        public bool HasCommands => _pending.Count != 0;
        public IReadOnlyCollection<Platform.Runtime.ICommand> Pending => _pending;
        public void Enqueue(Platform.Runtime.ICommand command) => _pending.Enqueue(command);
        public Platform.Runtime.ICommand Dequeue() => _pending.Dequeue();
    }

    [Fact]
    public async Task Custom_queue_retains_worker_admission_and_transfer_buffer()
    {
        var game = new Mock<IManagedGame>();
        game.SetupGet(g => g.Id).Returns("custom");
        game.SetupGet(g => g.Scope).Returns(Mock.Of<IGameScope>());
        var worker = new Mock<ICommandTarget>();
        worker.SetupSequence(w => w.TryAdd(It.IsAny<Platform.Runtime.ICommand>())).Returns(true).Returns(false);
        var gate = new object();
        var host = new ManagedGameHost(game.Object, worker.Object, Mock.Of<IGameRunner>(), gate,
            (_, _) => new CallbackCommand(() => { }), (_, run) => { run(); return Task.CompletedTask; },
            (_, save) => new CallbackCommand(() => save("image")), (_, _, _) => Task.CompletedTask,
            _ => { }, new GameHostLifecycle(gate));
        host.Send(RuntimeFixture.Message(host.Id, 1));
        Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message(host.Id, 2)));
        await host.Enqueue(() => { });
        var buffer = new List<IMessage>();
        await host.BeginTransfer(buffer, 1);
        host.Send(RuntimeFixture.Message(host.Id, 3));
        Assert.Single(buffer);
    }

    [Fact]
    public void Queue_rejects_excess_without_changing_order_and_reuses_space()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameQueue(0));
        Assert.Equal(17, new GameQueue("17").Capacity);
        Assert.Equal(GameQueue.DefaultCapacity, new GameQueue((string?)null).Capacity);
        var queue = new GameQueue(1);
        var first = new CallbackCommand(() => { });
        queue.Enqueue(first);
        Assert.Throws<ServerOverloadedException>(() => queue.Enqueue(first));
        var admission = new ReservableGameQueue(queue);
        Assert.Throws<ServerOverloadedException>(() => admission.Enqueue(first));
        Assert.Same(first, admission.Dequeue());
        admission.Enqueue(first);
        Assert.True(admission.HasCommands);
        Assert.Same(first, Assert.Single(admission.Pending));
    }

    [Fact]
    public void Incoming_orders_reserve_once_and_rejected_submissions_return_space()
    {
        var queue = new ReservableGameQueue(new GameQueue(1));
        var owner = new Mock<IGameRunner>();
        var command = new CallbackCommand(() => { });
        Assert.Throws<ServerOverloadedException>(() => queue.Submit(owner.Object, _ => false));
        IGameRunner? reserved = null;
        queue.Submit(owner.Object, ticket => { reserved = ticket; return true; });
        Assert.Throws<ServerOverloadedException>(() => queue.Enqueue(command));
        reserved!.Post(command);
        reserved.Execute();
        reserved.Wake();
        owner.Verify(x => x.Wake(), Times.Exactly(2));
        owner.Verify(x => x.Execute(), Times.Once);
        Assert.Throws<InvalidOperationException>(() => reserved.Post(command));
        Assert.Same(command, queue.Dequeue());
        Assert.Throws<InvalidOperationException>(() => queue.Submit(owner.Object, ticket =>
        {
            ticket.Post(command);
            throw new InvalidOperationException();
        }));
        Assert.Throws<ServerOverloadedException>(() => queue.Enqueue(command));
        Assert.Same(command, queue.Dequeue());
    }

    [Fact]
    public async Task Busy_game_rejects_before_acceptance_and_other_game_still_runs()
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter())
            RuntimeFixture.Register(GameDependencies.Queue, _ => new GameQueue(1));
        var host = fixture.Runtime.Start("busy");
        var other = fixture.Runtime.Start("other");
        await other.BeginTransfer([], 10);
        other.Send(RuntimeFixture.Message(other.Id, 0));
        Assert.Throws<ServerOverloadedException>(() => other.Send(RuntimeFixture.Message(other.Id, 9)));
        await other.CancelTransfer();
        await other.Execute(() => { });
        Assert.True(SpinWait.SpinUntil(() => fixture.Seen.Count == 1, TimeSpan.FromSeconds(10)));
        Assert.Equal(0, Assert.Single(fixture.Seen).Value);
        fixture.Seen.Clear();
        using var release = new ManualResetEventSlim();
        var blocked = host.Execute(() => release.Wait(TimeSpan.FromSeconds(10)));
        try
        {
            host.Send(RuntimeFixture.Message(host.Id, 1));
            Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message(host.Id, 2)));
            other.Send(RuntimeFixture.Message(other.Id, 3));
        }
        finally { release.Set(); }
        await blocked;
        Assert.True(SpinWait.SpinUntil(() => fixture.Seen.Count == 2, TimeSpan.FromSeconds(10)));
        await Task.WhenAll(host.Execute(() => { }), other.Execute(() => { }));
        await Task.WhenAll(host.Enqueue(() => { }), other.Enqueue(() => { })).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { 1, 3 }, fixture.Seen.Select(x => x.Value).Order());
    }
}
