using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class AttributedMemberAnalyzer : AbstractAnalyzerEx<ISymbol>
{
    public AttributedMemberAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, ISymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllMembers);
    }

    protected override Task Process(AnalyzerProjectData projectData, ISymbol[] symbols, CancellationToken token)
    {
        var исключения = """
                         FactAttribute,
                         QueryAttribute,
                         DeleteAttribute,
                         UpdateAttribute,
                         InsertAttribute,
                         """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        foreach (var symbol in symbols)
        {
            if (token.IsCancellationRequested) break;

            var attrs = symbol.GetAttributes().Select(e => e.AttributeClass!).ToSymbolHashSet();
            if (attrs.Count == 0) continue;

            if(attrs.Any(AnalyzerState.UsedTypes.Contains))
            {
                projectData.AddUsed(symbol);
            }
            else if (attrs.Any(a => исключения.Contains(a.Name)))
            {
                projectData.AddUsed(symbol);
            }
        }

        return Task.CompletedTask;
    }
}