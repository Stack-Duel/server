using System.Reflection;

namespace StackDuel.ArchitectureTests;

public class SolutionMembershipTests
{
    [Fact]
    public void Every_Project_On_Disk_Is_In_The_Solution()
    {
        DirectoryInfo serverRoot = ServerRoot();
        string solution = File.ReadAllText(Path.Combine(serverRoot.FullName, "StackDuel.slnx"));

        IReadOnlyList<string> missing =
        [
            .. serverRoot
                .GetDirectories("StackDuel.*")
                .SelectMany(project => project.GetFiles("*.csproj"))
                .Select(project => project.Name)
                .Where(name => !solution.Contains(name, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal),
        ];

        Assert.Empty(missing);
    }

    private static DirectoryInfo ServerRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StackDuel.slnx")))
        {
            directory = directory.Parent;
        }

        return directory
            ?? throw new InvalidOperationException("Could not locate StackDuel.slnx above the test assembly.");
    }
}