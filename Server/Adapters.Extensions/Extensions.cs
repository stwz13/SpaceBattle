using System.Diagnostics.Metrics;
using System.Xml;
using System.Xml.Linq;
using Platform.Contracts;

namespace Adapters.Extensions;

public sealed class XmlModule : IApplicationModule
{
    public string Id => "xml";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) => registration.Provide<ICheckpointCodec, XmlCheckpoint>(Lifetime.Process);
}
public sealed class XmlCheckpoint : ICheckpointCodec
{
    public byte[] Encode(byte[] data) => System.Text.Encoding.UTF8.GetBytes(new XElement("checkpoint", Convert.ToBase64String(data)).ToString());
    public byte[] Decode(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var root = XElement.Load(reader);
        if (root.Name != "checkpoint" || root.HasElements || root.HasAttributes) throw new InvalidDataException();
        return Convert.FromBase64String(root.Value);
    }
}
public sealed class MetricsModule : IApplicationModule
{
    public string Id => "metrics";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) => registration.Provide<IMeasurements, Measurements>(Lifetime.Process);
}
public sealed class Measurements : IMeasurements, IDisposable
{
    private readonly Meter _meter = new("UniversalHost");
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Histogram<double>> _values = new();
    public void Record(string metric, double value) => _values.GetOrAdd(metric, key => _meter.CreateHistogram<double>(key)).Record(value);
    public void Dispose() => _meter.Dispose();
}
public sealed class AccessModule : IApplicationModule
{
    public string Id => "access";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) => registration.Provide<IAccess, StaffAccess>(Lifetime.Process);
}
public sealed class StaffAccess : IAccess
{
    private static readonly IAccess Profile = new PermissionProfile(
        [Permission.Execute, Permission.View, Permission.Result],
        ("operator", [Permission.Execute, Permission.View, Permission.Result,
            Permission.Export, Permission.Manage, Permission.Transfer]),
        ("guest", []));

    public bool Allows(string subject, Permission permission) => Profile.Allows(subject, permission);
}
