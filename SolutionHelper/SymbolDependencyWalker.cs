using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading.Tasks;
using SolutionHelper.Infrastructure;

namespace SolutionHelper;

class SymbolDependencyWalker : CSharpSyntaxWalker
{
    private const int MaxDepth = 5;

    private readonly SemanticModel _model;
    private readonly Project _project;
    private readonly HashSet<ISymbol> _visited;
    private readonly HashSet<Document> _docs;
    private readonly int _depth;
    private readonly IProgress<string> _progress;
    private readonly ConcurrentDictionary<DocumentId, (SyntaxNode root, SemanticModel? model)> _docCache;
    private readonly List<Task> _tasks = new();

    public Task WhenCompleted => Task.WhenAll(_tasks);

    public SymbolDependencyWalker(SemanticModel model, Project project, HashSet<ISymbol> visited, HashSet<Document> docs,
        int depth, IProgress<string> progress, ConcurrentDictionary<DocumentId, (SyntaxNode root, SemanticModel? model)> docCache)
    {
        _model = model;
        _project = project;
        _visited = visited;
        _docs = docs;
        _depth = depth;
        _progress = progress;
        _docCache = docCache;
    }

    public override void VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        var symbol = _model.GetSymbolInfo(node).Symbol;
        HandleSymbol(symbol);
        base.VisitInvocationExpression(node);
    }

    public override void VisitIdentifierName(IdentifierNameSyntax node)
    {
        _progress.Report($"Анализ {node.ToFullString()}");

        var symbol = _model.GetSymbolInfo(node).Symbol;
        HandleSymbol(symbol);
        base.VisitIdentifierName(node);
    }

    private void HandleSymbol(ISymbol? symbol)
    {
        if (symbol == null) return;
        if (symbol.Kind != SymbolKind.Method && symbol.Kind != SymbolKind.Property && symbol.Kind != SymbolKind.Field)
            return;

        symbol = symbol.OriginalDefinition;

        if (_visited.Contains(symbol, SymbolEqualityComparer.Default)) return;

        _tasks.Add(ExploreDependenciesAsync(symbol, _depth));
    }

    private async Task<(SyntaxNode root, SemanticModel? model)> GetRootAndModelAsync(Document doc)
    {
        if (_docCache.TryGetValue(doc.Id, out var cached))
            return cached;

        var root = await doc.GetSyntaxRootAsync().ConfigureAwait(false);
        var model = await doc.GetSemanticModelAsync().ConfigureAwait(false);
        var value = (root!, model);
        _docCache[doc.Id] = value;
        return value;
    }

    public async Task ExploreDependenciesAsync(ISymbol symbol, int depth)
    {
        if (_visited.Contains(symbol, SymbolEqualityComparer.Default) || depth > MaxDepth) return;
        _visited.Add(symbol);
        
        foreach (var loc in symbol.Locations)
        {
            if (loc.IsInSource)
            {
                var doc = _project.Solution.GetDocument(loc.SourceTree);
                if (doc is { FilePath: not null } && !doc.FilePath.EndsWith(".g.cs"))
                {
                    if (!_docs.Add(doc)) continue;

                    Debug.WriteLine(symbol + " => " + doc.Name);

                    var (root, model) = await GetRootAndModelAsync(doc).ConfigureAwait(false);
                    if (model == null) continue;

                    var walker = new SymbolDependencyWalker(model, _project, _visited, _docs, depth + 1, _progress, _docCache);
                    walker.Visit(root);
                    await walker.WhenCompleted.ConfigureAwait(false);
                }
            }
        }
    }
}

public static class DummyStaticUtilities
{
    public static bool DummyStaticMethod() => true;
}

public class DummySampleClass
{
    public bool DummySampleMethod() => true;
}