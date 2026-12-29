using Platform.Contracts;
using System.Text.Json;

namespace Platform.Tests;

public sealed class ConsoleErrorsTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(126, 1)]
    [InlineData(17, 17)]
    public async Task Profile_can_classify_private_errors_without_overriding_host_codes(int code, int expected)
    {
        using var errors = new StringWriter();
        IErrorMapper<ConsoleFailure>[] handlers =
            [new ErrorMapping<Exception, ConsoleFailure>(_ => new(code, "mapped"))];
        Task<int> Run(Exception ex) => ConsoleErrors.RunAsync(() =>
            ConsoleErrors.WithMappings(handlers, () => Task.FromException(ex)), errors);
        Assert.Equal(expected, await Run(new InvalidOperationException("private")));
        Assert.Equal(3, await Run(new Rejection(Failure.Forbidden)));
        Assert.DoesNotContain("private", errors.ToString());
    }

    [Fact]
    public async Task Console_reports_stable_errors_without_stack_traces()
    {
        using var errors = new StringWriter();
        Assert.Equal(0, await ConsoleErrors.RunAsync(() => Task.CompletedTask, errors));
        Assert.Empty(errors.ToString());
        async Task Check(Exception failure, int code, string message)
        {
            errors.GetStringBuilder().Clear();
            Assert.Equal(code, await ConsoleErrors.RunAsync(() => Task.FromException(failure), errors));
            Assert.Equal(message + Environment.NewLine, errors.ToString());
        }
        await Check(new Rejection(Failure.Forbidden), 3, "Rejection: Forbidden");
        await Check(new ArgumentException("Unknown command"), 2, "Invalid arguments: Unknown command");
        await Check(new JsonException("private payload"), 2, "Invalid JSON document.");
        await Check(new IOException("Destination exists."), 4, "I/O failure: Destination exists.");
        await Check(new InvalidOperationException("private details"), 1, "Host failure: InvalidOperationException");
    }
}
