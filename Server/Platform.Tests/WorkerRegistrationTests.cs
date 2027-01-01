using App.Scopes;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class WorkerRegistrationTests : IExceptionHandler
{
    void IExceptionHandler.Handle(ICommand command, Exception exception) => throw exception;

    [Fact]
    public void Route_override_is_preserved_by_the_builder()
    {
        var builder = new WorkerHostBuilder(1, 8, 4);
        Func<int, IConsistentHashRing<IServerThread>> routes = builder.RouteFactory;
        Assert.Same(routes, (builder with { RouteFactory = routes }).RouteFactory);
        Assert.Throws<ArgumentNullException>(() => builder with { RouteFactory = null! });
    }

    [Fact]
    public void Failed_composition_restores_the_callers_scope()
    {
        new InitCommand().Execute();
        App.Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", App.Ioc.Resolve<object>("IoC.Scope.Create")).Execute();
        var previous = App.Ioc.Resolve<object>("IoC.Scope.Current");
        var builder = new WorkerHostBuilder(1, 8, 4)
        {
            Configure = () => WorkerDependencies.Scheduler.Register(() => throw new IOException())
        };
        Assert.Throws<IOException>(() => builder.Build());
        Assert.Same(previous, App.Ioc.Resolve<object>("IoC.Scope.Current"));
    }

    [Fact]
    public async Task Factories_survive_scope_exit_and_do_not_leak_to_another_host()
    {
        var sizes = new List<int>();
        var errors = new List<IExceptionHandler>();
        var stops = new List<IServerThread>();
        var builder = new WorkerHostBuilder(1, 12, 4)
        {
            Configure = () =>
            {
                WorkerDependencies.Inbox.Register(() => size =>
                {
                    sizes.Add(size);
                    return new BlockingCommandQueue(size);
                });
                WorkerDependencies.Hash.Register(() => new Sha256HashFunction());
                WorkerDependencies.Errors.Register(() => handler =>
                {
                    errors.Add(handler);
                    return new SafeThreadCommandReceiver(handler);
                });
                WorkerDependencies.SoftStop.Register(() => target =>
                {
                    stops.Add(target);
                    return new SoftStopCommand(target, new ExceptionFactory());
                });
            }
        };
        Assert.Equal(0, builder.RouteFactory(2).Count);
        await using (var host = builder.Build())
        {
            var binding = host.Attach(this);
            binding.Start();
            Assert.Equal(2, await Task.Run(host.AddWorker));
            await binding.SoftStop();
        }
        await using var other = new WorkerHost(1, 8, 4);
        Assert.Equal([12, 12], sizes);
        Assert.Same(this, Assert.Single(errors));
        Assert.Equal(2, stops.Count);
    }
}
