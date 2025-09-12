using System.IO;
using System.Linq;

namespace SolutionHelper.Infrastructure;

public static class ConfigFileHelper
{
    public static IEnumerable<(string content, string fileName)> FindAllConfigFiles(string projectFilePath)
    {
        var directory = Path.GetDirectoryName(projectFilePath);
        foreach (var path in Directory.EnumerateFiles(directory!, "*.config", SearchOption.AllDirectories)
                     .Where(path => !path.Contains("\\obj\\") &&
                                    !path.Contains("\\bin\\") &&
                                    !path.EndsWith(".dll.config", StringComparison.OrdinalIgnoreCase) &&
                                    !path.EndsWith(".exe.config", StringComparison.OrdinalIgnoreCase) &&
                                    !path.EndsWith("packages.config", StringComparison.OrdinalIgnoreCase)))
        {
            var content = File.ReadAllText(path);
            yield return (content, path);
        }
    }
}
