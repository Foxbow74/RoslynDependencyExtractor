using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class Analyzer9AttributedTypes : AbstractAnalyzerEx<ISymbol>
{
    public override string Name => "Attributed 1 Types";

    protected override IEnumerable<(AnalyzerProjectData, ISymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override Task Process(AnalyzerProjectData projectData, ISymbol[] symbols, CancellationToken token)
    {
        var usedImplicitly = """
                             UsedImplicitlyAttribute,
                             DictionaryBehaviourAttribute,
                             ScriptingVisibleAttribute,
                             """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        foreach (var symbol in symbols)
        {
            if (token.IsCancellationRequested) break;

            foreach (var attr in symbol.GetAttributes().Select(e => e.AttributeClass!))
            {
                foreach (var attrBaseType in attr.SelfAndBaseTypes())
                {
                    if (usedImplicitly.Contains(attrBaseType.Name))
                    {
                        projectData.Data.AddUsed(symbol);
                    }
                }

                projectData.Data.AddUsed(attr);
            }
        }

        return Task.CompletedTask;
    }
}