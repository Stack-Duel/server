using Spectre.Console;
using StackDuel.Data.Commands;
using StackDuel.Data.Infrastructure;
using System.CommandLine;

namespace StackDuel.Data;

internal static class DataCli
{
    private static async Task<int> Main(string[] args)
    {
        RootCommand root = new("StackDuel database migration and seeding tool.")
        {
            MigrateCommand.Create(),
            SeedCommand.Create(),
            StatusCommand.Create(),
            BaselineCommand.Create(),
            ResetCommand.Create(),
            GrantAdminCommand.Create(),
            NewScriptCommand.Create(),
        };

        InvocationConfiguration configuration = new() { EnableDefaultExceptionHandler = false };

        try
        {
            return await root.Parse(args).InvokeAsync(configuration);
        }
        catch (ConnectionConfigurationException exception)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");
            return UpgradeRunner.Failure;
        }
        catch (Exception exception)
        {
            AnsiConsole.MarkupLine("[red]Unexpected failure.[/]");
            AnsiConsole.WriteException(exception, ExceptionFormats.ShortenPaths);
            return UpgradeRunner.Failure;
        }
    }
}