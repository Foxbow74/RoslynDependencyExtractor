using System.Diagnostics;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class AnalyzerATypeReflectionCollector : AbstractAnalyzerEx<Document>
{
    private readonly string _name;
    private readonly string _methodName;
    private readonly ConcurrentSymbolHashSet<INamedTypeSymbol> _target;

    public AnalyzerATypeReflectionCollector(
        string name,
        string methodName,
        ConcurrentSymbolHashSet<INamedTypeSymbol> target)
    {
        _name = name;
        _methodName = methodName;
        _target = target;
    }

    public override string Name => _name;

    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(
        IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.SourceDocuments);
    }

    protected override async Task Process(
        AnalyzerProjectData projectData,
        Document[] documents,
        CancellationToken token)
    {
        await ReflectionInvocationSearch.CollectTypesAsync(documents, _methodName, _target, token, projectData);
    }
}
