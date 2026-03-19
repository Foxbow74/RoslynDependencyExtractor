using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

/// <summary>
/// Анализатор, который находит члены с определёнными атрибутами и отмечает их как используемые.
/// </summary>
public class AnalyzerEAttributedMember : AbstractAnalyzerEx<ISymbol>
{
    public override string Name => "Attributed 3 Members";
    protected override IEnumerable<(AnalyzerProjectData, ISymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllMembers);
    }

    protected override Task Process(AnalyzerProjectData projectData, ISymbol[] symbols, CancellationToken token)
    {
        var usedImplicitly = """
                             FactAttribute,
                             QueryAttribute,
                             DeleteAttribute,
                             UpdateAttribute,
                             InsertAttribute,
                             TestMethodAttribute
                             UsedImplicitlyAttribute,
                             DictionaryBehaviourAttribute,
                             ScriptingVisibleAttribute,
                             """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        foreach (var symbol in symbols)
        {
            if (token.IsCancellationRequested) break;

            var attrs = symbol.GetAttributes().Select(e => e.AttributeClass!).ToSymbolHashSet();
            if (attrs.Count == 0) continue;

            foreach (var attr in attrs)
            {
                projectData.Data.AddUsed(attr);

                foreach (var attrBaseType in attr.SelfAndBaseTypes())
                {
                    if (usedImplicitly.Contains(attrBaseType.Name))
                    {
                        projectData.Data.AddUsed(symbol);
                    }
                }
            }

        }

        return Task.CompletedTask;
    }
}