using Platform.Contracts;
using System.Text.Json;

public static class ConsoleErrors
{
    public static async Task<int> RunAsync(Func<Task> execute, TextWriter errors)
    {
        try
        {
            await execute();
            return 0;
        }
        catch (Rejection rejection)
        {
            errors.WriteLine($"Rejection: {rejection.Reason}");
            return 3;
        }
        catch (ArgumentException error)
        {
            errors.WriteLine("Invalid arguments: " + error.Message);
            return 2;
        }
        catch (JsonException)
        {
            errors.WriteLine("Invalid JSON document.");
            return 2;
        }
        catch (IOException error)
        {
            errors.WriteLine("I/O failure: " + error.Message);
            return 4;
        }
        catch (Exception error)
        {
            errors.WriteLine($"Host failure: {error.GetType().Name}");
            return 1;
        }
    }
}
