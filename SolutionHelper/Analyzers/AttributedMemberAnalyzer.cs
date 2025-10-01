using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Linq;

namespace SolutionHelper.Analyzers;

/// <summary>
/// Анализатор, который находит члены с определёнными атрибутами и отмечает их как используемые.
/// </summary>
public class AttributedMemberAnalyzer : AbstractAnalyzerEx<ISymbol>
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
                             """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        foreach (var symbol in symbols)
        {
            if (token.IsCancellationRequested) break;

            var attrs = symbol.GetAttributes().Select(e => e.AttributeClass!).ToSymbolHashSet();
            if (attrs.Count == 0) continue;

            foreach (var attr in attrs)
            {
                projectData.Data.AddUsed(attr);

                if (usedImplicitly.Contains(attr.Name))
                {
                    projectData.Data.AddUsed(symbol);
                }

                foreach (var attrBaseType in attr.BaseTypes())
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