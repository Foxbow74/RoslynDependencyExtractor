using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class TypeReflectionCollector : AbstractAnalyzerEx<Document>
{
    private readonly string _name;
    private readonly string _methodName;
    private readonly ConcurrentSymbolHashSet<INamedTypeSymbol> _target;

    public TypeReflectionCollector(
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
        await ReflectionInvocationSearch.CollectTypesAsync(documents, _methodName, _target, token);
        //foreach (var symbol in _target)
        //{
        //    projectData.Data.AddUsed(symbol);
        //}
    }
}
