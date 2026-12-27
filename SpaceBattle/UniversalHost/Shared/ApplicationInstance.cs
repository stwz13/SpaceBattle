using Platform.Contracts;

public sealed record ApplicationInstance(IInstanceMaintenance Maintenance, Func<Request, Task<Reply>> Invoke);
