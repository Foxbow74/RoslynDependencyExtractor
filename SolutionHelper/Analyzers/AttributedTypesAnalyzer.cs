using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class AttributedTypesAnalyzer : AbstractAnalyzerEx<ISymbol>
{
    public override string Name => "Attributed 1 Types";

    protected override IEnumerable<(AnalyzerProjectData, ISymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override Task Process(AnalyzerProjectData projectData, ISymbol[] symbols, CancellationToken token)
    {
        foreach (var symbol in symbols)
        {
            if (token.IsCancellationRequested) break;

            var attrs = symbol.GetAttributes().Select(e => e.AttributeClass!).ToSymbolHashSet();
            
            foreach (var attr in attrs)
            {
                projectData.Data.AddUsed(attr);
            }
        }

        return Task.CompletedTask;
    }
}