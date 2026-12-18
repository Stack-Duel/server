using Spectre.Console;
using StackDuel.Data.Infrastructure;
using StackDuel.Data.Migrations;
using System.CommandLine;
using System.Text.RegularExpressions;

namespace StackDuel.Data.Commands;

internal static partial class NewScriptCommand
{
    [GeneratedRegex(
        @"\A[A-Za-z0-9][A-Za-z0-9_-]*\z",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex ValidScriptName();

    public static Command Create()
    {
        Argument<string> groupName = new("group") { Description = "Script group: schema, reference, dev, or e2e." };
        Argument<string> scriptName = new("name") { Description = "Script name, without a date prefix or .sql extension." };
        Command command = new("new-script", "Create an empty SQL script with the next dated filename.")
        {
            Arguments = { groupName, scriptName },
        };

        command.SetAction(parseResult =>
        {
            string? group = parseResult.GetValue(groupName);
            string? name = parseResult.GetValue(scriptName);

            if (group is null || name is null)
                return UpgradeRunner.Failure;

            if (!TryResolveGroup(group, out string groupDirectory))
                return UpgradeRunner.Failure;

            try
            {
                string createdPath = CreateScript(groupDirectory, name, DateOnly.FromDateTime(DateTime.Now));
                AnsiConsole.MarkupLine($"[green]Created[/] {Markup.Escape(createdPath)}");
                return UpgradeRunner.Success;
            }
            catch (ArgumentException exception)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(exception.Message)}[/]");
                return 1;
            }
            catch (IOException exception)
            {
                AnsiConsole.MarkupLine($"[red]Could not create script:[/] {Markup.Escape(exception.Message)}");
                return 1;
            }
        });

        return command;
    }

    internal static string CreateScript(string groupDirectory, string scriptName, DateOnly date)
    {
        if (!ValidScriptName().IsMatch(scriptName))
        {
            throw new ArgumentException(
                "Script name must start with a letter or digit and contain only letters, digits, hyphens, or underscores.",
                nameof(scriptName)
            );
        }

        if (!Directory.Exists(groupDirectory))
            throw new DirectoryNotFoundException($"Script group directory does not exist: {groupDirectory}");

        string datePrefix = date.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        int nextSequence = Directory
            .EnumerateFiles(groupDirectory, $"{datePrefix}*.sql", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(fileName =>
                fileName is not null
                && fileName.Length >= 13
                && fileName.AsSpan(0, 8).SequenceEqual(datePrefix)
                && fileName.AsSpan(8, 4).IndexOfAnyExceptInRange('0', '9') < 0
                && fileName[12] == '_'
            )
            .Select(fileName => int.Parse(fileName!.AsSpan(8, 4), System.Globalization.CultureInfo.InvariantCulture))
            .DefaultIfEmpty(-1)
            .Max() + 1;

        while (nextSequence <= 9999)
        {
            string fileName = $"{datePrefix}{nextSequence:D4}_{scriptName}.sql";
            string path = Path.Combine(groupDirectory, fileName);

            try
            {
                using (FileStream _ = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                return path;
            }
            catch (IOException) when (File.Exists(path))
            {
                nextSequence++;
            }
        }

        throw new IOException($"No script sequence numbers remain for {datePrefix} in {groupDirectory}.");
    }

    private static bool TryResolveGroup(string? groupName, out string groupDirectory)
    {
        ScriptGroup? group = SeedScriptGroups.Everything.FirstOrDefault(candidate =>
            candidate.Name.Equals(groupName, StringComparison.OrdinalIgnoreCase)
        );

        if (group is null)
        {
            AnsiConsole.MarkupLine("[red]Unknown script group.[/] Choose one of: schema, reference, dev, e2e.");
            groupDirectory = string.Empty;
            return false;
        }

        string workingDirectory = Directory.GetCurrentDirectory();
        string projectScriptsDirectory = Path.Combine(workingDirectory, "StackDuel.Data", "Scripts");
        string localScriptsDirectory = Path.Combine(workingDirectory, "Scripts");
        string scriptsDirectory = Directory.Exists(projectScriptsDirectory)
            ? projectScriptsDirectory
            : localScriptsDirectory;
        string folderName = group.Name switch
        {
            "schema" => "Schema",
            "reference" => "Reference",
            "dev" => "Dev",
            "e2e" => "E2E",
            _ => throw new InvalidOperationException($"Unsupported script group: {group.Name}"),
        };
        groupDirectory = Path.Combine(scriptsDirectory, folderName);

        if (Directory.Exists(groupDirectory))
            return true;

        AnsiConsole.MarkupLine("[red]Could not find the script group directory.[/] Run this command from the repository root or StackDuel.Data directory.");
        return false;
    }
}