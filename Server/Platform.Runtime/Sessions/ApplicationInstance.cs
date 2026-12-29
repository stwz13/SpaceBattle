using Platform.Contracts;

namespace Platform.Runtime;

public sealed record ApplicationInstance(IInstanceMaintenance Maintenance, Func<Request, Task<Reply>> Invoke);
