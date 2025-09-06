using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class AttributedMemberAnalyzer : AbstractAnalyzer
{
    public AttributedMemberAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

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

            var attrs = symbol.GetAttributes().Select(e => e.AttributeClass!).ToSymbolHashSet();
            if (attrs.Count == 0) continue;

            if(attrs.Any(AnalyzerState.UsedTypes.Contains))
            {
                projectData.AddUsed(symbol);
                continue;
            }

            if (attrs.Any(a=> исключения.Contains(a.Name)))
            {
                projectData.AddUsed(symbol);
                continue;
            }

            current++;
            projectData.HeaderedData?.Progress.Report($"({current / total:P1})");
        }

        return Task.CompletedTask;
    }
}