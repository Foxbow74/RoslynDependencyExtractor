using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using static SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer;

namespace SolutionHelper.Analyzers;

public class CheckAttributedMembers : AbstractAnalyzer
{
    public override Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        var исключения = """
                         FactAttribute,
                         QueryAttribute,
                         DeleteAttribute,
                         UpdateAttribute,
                         InsertAttribute,
                         """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        var total = (float)projectData.AllMembers.Count;
        var current = 0;

        foreach (var symbol in projectData.AllMembers)
        {
            if (token.IsCancellationRequested) break;

            var attrs = symbol.GetAttributes().Select(e => e.AttributeClass!).ToHashSet(SymbolStringComparer<ISymbol>.Instance);
            if (attrs.Count == 0) continue;

            if(attrs.Any(GlobalInfo.UsedTypes.Contains))
            {
                GlobalInfo.UsedMembers.Add(symbol);
                continue;
            }

            if (attrs.Any(a=> исключения.Contains(a.Name)))
            {
                GlobalInfo.UsedMembers.Add(symbol);
                continue;
            }

            current++;
            projectData.HeaderedData.Progress.Report($"({current / total:P1})");
        }

        return Task.CompletedTask;
    }
}