using Adapters.Execution;
using Platform.Contracts;

public static class RequestConsole
{
    public static async Task ReadCommands(ManagementContext context)
    {
        while (Console.ReadLine() is { } line)
        {
            try { Console.WriteLine(Wire.Write(await context.Instance.Invoke(context.Subject, Wire.Read<Request>(line)))); }
            catch (System.Text.Json.JsonException) { Console.WriteLine(Wire.Write(new Reply(Guid.NewGuid(), 0, Error: Failure.InvalidInput))); }
        }
    }
}
