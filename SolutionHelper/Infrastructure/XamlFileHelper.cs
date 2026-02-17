using Microsoft.CodeAnalysis;
using System.IO;
using System.Text.RegularExpressions;

namespace SolutionHelper.Infrastructure;

public static class XamlFileHelper
{
    public static IEnumerable<(string content, string fileName)> FindAllXamlFiles(string projectFilePath, IEnumerable<MetadataReference> metadataReference, bool includeReferences = false)
    {
        var directory = Path.GetDirectoryName(projectFilePath);

        foreach (var path in Directory
                     .EnumerateFiles(directory, "*.xaml", SearchOption.AllDirectories)
                     .Where(path => !path.EndsWith(".g.xaml", StringComparison.OrdinalIgnoreCase) &&
                                    !path.EndsWith(".g.i.xaml", StringComparison.OrdinalIgnoreCase) &&
                                    !path.Contains(@"\\obj\\") &&
                                    !path.Contains(@"\\bin\\") &&
                                    !IsFullyCommentedFile(path)))
        {
            //if (DateTime.Today == new DateTime(2026, 2, 03))
            //{
            //    if (!path.Contains("∆ÛÌ‡ÎŒ·ÏÂÌ‡—‚Â‰ÂÌËˇÏË√ËÒ≈ˆÔCatalogView")) continue;
            //}

            var content = File.ReadAllText(path);

            //if (DateTime.Today == new DateTime(2026, 2, 03))
            //{
            //    if (!content.Contains("‡ÌÍÂÚËÓ‚‡ÌËÂConverters:¿ÌÍÂÚ‡ŒÚ‚ÂÚTemplateSelector")) continue;
            //}

            yield return (content, path);
        }

        if (includeReferences)
        {
            foreach (var peRef in metadataReference.OfType<PortableExecutableReference>())
            {
                var assemblyPath = peRef.FilePath;
                if (!string.IsNullOrEmpty(assemblyPath) && File.Exists(assemblyPath))
                {
                    List<(string content, string fileName)> contents = new();
                    try
                    {
                        var assembly = System.Reflection.Assembly.LoadFrom(assemblyPath);
                        foreach (var resourceName in assembly.GetManifestResourceNames())
                        {
                            if (resourceName.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                            {
                                using var stream = assembly.GetManifestResourceStream(resourceName);
                                if (stream != null)
                                {
                                    contents.Add((new StreamReader(stream).ReadToEnd(), resourceName));
                                }
                            }
                        }
                    }
                    catch
                    {
                    }

                    foreach (var tuple in contents)
                    {
                        yield return tuple;
                    }
                }
            }
        }
    }

    public static bool IsFullyCommentedFile(string path)
    {
        var content = File.ReadAllText(path);
        var noWhitespace = Regex.Replace(content, "\\s+", "");
        return noWhitespace.StartsWith("<!--") && noWhitespace.EndsWith("-->");
    }
}
