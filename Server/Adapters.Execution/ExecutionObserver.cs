using Platform.Contracts;
using System.Diagnostics;

namespace Adapters.Execution;

internal sealed class ExecutionObserver(IMeasurements? metrics)
{
    public void Measure(string name, double value)
    {
        try { metrics?.Record(name, value); }
        catch (Exception error) { Trace.TraceError("Observer {0}", error.GetType().Name); }
    }
}
