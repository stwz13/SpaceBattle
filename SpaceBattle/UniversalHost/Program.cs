Environment.ExitCode = await ConsoleErrors.RunAsync(() => HostCommand.ExecuteAsync(args), Console.Error);
