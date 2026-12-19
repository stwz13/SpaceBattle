using Adapters.Execution;
using Adapters.Extensions;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class CapabilityTests
{
    [Fact]
    public void Optional_services_resolve_independently_and_are_cached()
    {
        using var access = new ProfileBuilder().Add(new AccessModule()).Build().Start();
        Assert.IsType<StaffAccess>(access.GetOptional<IAccess>());
        Assert.Same(access.Get<IAccess>(), access.GetOptional<IAccess>());
        Assert.Null(access.GetOptional<ICheckpointCodec>());
        Assert.Null(access.GetOptional<IMeasurements>());
        Assert.Null(access.GetOptional<IAccess>(2));
        using var codec = new ProfileBuilder().Add(new XmlModule()).Build().Start();
        Assert.IsType<XmlCheckpoint>(codec.GetOptional<ICheckpointCodec>());
        Assert.Null(codec.GetOptional<IAccess>());
        using var metrics = new ProfileBuilder().Add(new MetricsModule()).Build().Start();
        Assert.IsType<Measurements>(metrics.GetOptional<IMeasurements>());
        Assert.Null(metrics.GetOptional<ICheckpointCodec>());
        codec.Dispose();
        Assert.Throws<ObjectDisposedException>(() => codec.GetOptional<ICheckpointCodec>());
    }
}
