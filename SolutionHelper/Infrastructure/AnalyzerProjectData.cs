using Microsoft.CodeAnalysis;
using SolutionHelper.Tabs;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace SolutionHelper.Infrastructure;

public class AnalyzerProjectData : AbstractNotifier
{
    private readonly HashSet<Type> _analyzersDone = [];

    public AnalyzerProjectData(AnalyzerWorkspaceData data, string name, IEnumerable<Project> projects)
    {
        var arr = projects.ToArray();
        Debug.Assert(arr.Length > 0);

        Name = name;
        Data = data;
        Projects = arr;
        FilePath = arr[0].FilePath!;
        Solution = arr[0].Solution;
        AssemblyName = arr[0].AssemblyName;
        PortableExecutableReferences =  arr.SelectMany(p => p.MetadataReferences).OfType<PortableExecutableReference>().ToList();
        SourceDocuments = BuildDocumentsFilter(arr[0]);

        Compilations = arr.Select(data.GetCompilation).ToList();
    }

    public void AddUsed(ISymbol symbol)
    {
        Data.AddUsed(symbol);
    }

    public bool ApplyAnalyzers(IAnalyzer analyzer)
    {
        if (_analyzersDone.Add(analyzer.GetType()))
        {
            return true;
        }
        return false;
    }

    public Project[] Projects { get; set; }

    public List<Compilation> Compilations { get; set; }

    private List<PortableExecutableReference> PortableExecutableReferences { get; set; }

    public string FilePath { get; }

    public string Name { get; }

    public Solution Solution { get; }

    public AnalyzerWorkspaceData Data { get; }

    public ConcurrentSymbolHashSet<INamedTypeSymbol> AllTypes { get; } = new();

    public Dictionary<ISymbol,List<Solution>> UseOther { get; } = new();

    public ConcurrentSymbolHashSet<ISymbol> AllMembers { get; set; } = new();
    
    public HeaderedData HeaderedData { get; set; }

    public ImmutableHashSet<Document> SourceDocuments { get; }
    public string AssemblyName { get; }

    private static ImmutableHashSet<Document> BuildDocumentsFilter(Project project)
    {
        var result =  project.Documents
            .Where(d => d is { SupportsSyntaxTree: true, FilePath: not null } && d.FilePath.EndsWith(".cs") && !IsGeneratedPath(d.FilePath))
            .ToImmutableHashSet();
        
        return result;

    }

    private static bool IsGeneratedPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        path = path.Replace('/', '\\');
        return path.Contains(@"\obj\")
               || path.Contains(@"\bin\")
               || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase);
    }

    public override string ToString()
    {
        return "PD " + Name;
    }

    public IEnumerable<(string content, string fileName)> FindAllXamlFiles(bool includeReferences = false)
    {
        var directory = Path.GetDirectoryName(FilePath);

        foreach (var path in Directory
                     .EnumerateFiles(directory, "*.xaml", SearchOption.AllDirectories)
                     .Where(path => !path.EndsWith(".g.xaml", StringComparison.OrdinalIgnoreCase) &&
                                    !path.EndsWith(".g.i.xaml", StringComparison.OrdinalIgnoreCase) &&
                                    !path.Contains(@"\obj\") &&
                                    !path.Contains(@"\bin\") &&
                                    !IsFullyCommentedFile(path)))
        {
            var content = File.ReadAllText(path);
            yield return (content, path);
        }

        if (includeReferences)
        {
            // Resources from referenced assemblies
            foreach (var peRef in PortableExecutableReferences)
            {
                var assemblyPath = peRef.FilePath;
                if (!string.IsNullOrEmpty(assemblyPath) && File.Exists(assemblyPath))
                {
                    List<(string content, string fileName)> contents = [];
                    try
                    {
                        var assembly = System.Reflection.Assembly.LoadFrom(assemblyPath);
                        foreach (var resourceName in assembly.GetManifestResourceNames())
                        {
                            if (resourceName.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                            {
                                // Extract the resource to a temp file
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

    private static bool IsFullyCommentedFile(string path)
    {
        var content = File.ReadAllText(path);
        var noWhitespace = Regex.Replace(content, @"\s+", "");

        // Если весь файл — комментарий или пустой
        return noWhitespace.StartsWith("<!--") && noWhitespace.EndsWith("-->");
    }

}