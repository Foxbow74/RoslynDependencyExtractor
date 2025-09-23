using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using SolutionHelper.Tabs;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace SolutionHelper.Infrastructure;

public class AnalyzerProjectData : NotifierBase
{
    private readonly HashSet<Type> _analyzersDone = [];
    private readonly ConcurrentDictionary<ISymbol, Lazy<Task<ImmutableArray<ReferencedSymbol>>>> _referenceCache = new(SymbolEqualityComparer.Default);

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

    public Task<ImmutableArray<ReferencedSymbol>> GetReferencesAsync(ISymbol symbol, CancellationToken cancellationToken)
    {
        if (symbol == null) throw new ArgumentNullException(nameof(symbol));

        var lazy = _referenceCache.GetOrAdd(symbol,
            _ => new Lazy<Task<ImmutableArray<ReferencedSymbol>>>(async () => [..(await SymbolFinder.FindReferencesAsync(symbol, Solution, SourceDocuments, cancellationToken: cancellationToken))],
                LazyThreadSafetyMode.ExecutionAndPublication));

        return lazy.Value;
    }

    public void StoreReferences(ISymbol symbol, ImmutableArray<ReferencedSymbol> references)
    {
        if (symbol == null) throw new ArgumentNullException(nameof(symbol));

        _referenceCache[symbol] = new Lazy<Task<ImmutableArray<ReferencedSymbol>>>(() => Task.FromResult(references), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public bool HasCachedReferences(ISymbol symbol)
    {
        if (symbol == null) throw new ArgumentNullException(nameof(symbol));

        return _referenceCache.ContainsKey(symbol);
    }

    public bool SetAnalyzerDone(IAnalyzerEx analyzer)
    {
        if (_analyzersDone.Add(analyzer.GetType()))
        {
            return true;
        }
        return false;
    }

    public bool IsAnalyzerDone(IAnalyzerEx analyzer)
    {
        return _analyzersDone.Contains(analyzer.GetType());
    }

    public void ClearAnalyzersDone()
    {
        _analyzersDone.Clear();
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

    public IEnumerable<(string content, string fileName)> FindAllXamlFiles(bool includeReferences = false) =>
        XamlFileHelper.FindAllXamlFiles(FilePath, PortableExecutableReferences, includeReferences);

    public IEnumerable<(string content, string fileName)> FindAllConfigFiles() =>
        ConfigFileHelper.FindAllConfigFiles(FilePath);

}