using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Diagnostics;
using SolutionHelper.Infrastructure;

namespace SolutionHelper;

class DependencyWalker : CSharpSyntaxWalker
{
    private const int MaxDepth = 5;

    private readonly SemanticModel _model;
    private readonly Project _project;
    private readonly HashSet<ISymbol> _visited;
    private readonly HashSet<Document> _docs;
    private readonly int _depth;
    private readonly IProgress<string> _progress;

    public DependencyWalker(SemanticModel model, Project project, HashSet<ISymbol> visited, HashSet<Document> docs,
        int depth, IProgress<string> progress)
    {
        _model = model;
        _project = project;
        _visited = visited;
        _docs = docs;
        _depth = depth;
        _progress = progress;
    }

    public override void VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        var symbol = _model.GetSymbolInfo(node).Symbol;
        if (symbol == null) return;
        if (symbol.Kind != SymbolKind.Method && symbol.Kind != SymbolKind.Property && symbol.Kind != SymbolKind.Field)
            return;

        symbol = symbol.OriginalDefinition;

        if (_visited.Contains(symbol, SymbolEqualityComparer.Default)) return;

        CollectDependenciesAsync(symbol, _depth).GetAwaiter().GetResult();
        base.VisitInvocationExpression(node);
    }

    public override void VisitIdentifierName(IdentifierNameSyntax node)
    {
        _progress.Report($"Анализ {node.ToFullString()}");
        
        var symbol = _model.GetSymbolInfo(node).Symbol;
        if (symbol == null) return;
        if (symbol.Kind != SymbolKind.Method && symbol.Kind != SymbolKind.Property && symbol.Kind != SymbolKind.Field)
            return;

        symbol = symbol.OriginalDefinition;

        if (_visited.Contains(symbol, SymbolEqualityComparer.Default)) return;

        CollectDependenciesAsync(symbol, _depth).GetAwaiter().GetResult();
        base.VisitIdentifierName(node);
    }

    public async Task CollectDependenciesAsync(ISymbol symbol, int depth)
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

                    var root = await loc.SourceTree.GetRootAsync().ConfigureAwait(false);
                    var model = await doc.GetSemanticModelAsync().ConfigureAwait(false);
                    if (model == null) continue;

                    var walker = new DependencyWalker(model, _project, _visited, _docs, depth + 1, _progress);
                    walker.Visit(root);
                }
            }
        }
    }
}

public static class FakeStaticClass
{
    public static bool FakeStaticClassMethod() => true;
}

public class FakeClass
{
    public bool FakeClassMethod() => true;
}