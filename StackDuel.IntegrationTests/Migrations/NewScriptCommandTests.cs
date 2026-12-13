using StackDuel.Data.Commands;

namespace StackDuel.IntegrationTests.Migrations;

public sealed class NewScriptCommandTests
{
    private static readonly DateOnly ScriptDate = new(2026, 12, 13);

    [Fact]
    public void CreateScript_AddsDateAndNextSequenceToName()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;

        try
        {
            string first = NewScriptCommand.CreateScript(directory, "AddStats", ScriptDate);
            string second = NewScriptCommand.CreateScript(directory, "AddIndexes", ScriptDate);

            Assert.Equal("202612130000_AddStats.sql", Path.GetFileName(first));
            Assert.Equal("202612130001_AddIndexes.sql", Path.GetFileName(second));
            Assert.Empty(File.ReadAllText(first));
            Assert.Empty(File.ReadAllText(second));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void CreateScript_RejectsPathCharactersInName()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;

        try
        {
            Assert.Throws<ArgumentException>(() => NewScriptCommand.CreateScript(directory, "../escape", ScriptDate));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
