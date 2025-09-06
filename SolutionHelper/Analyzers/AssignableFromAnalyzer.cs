using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class AssignableFromAnalyzer : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public AssignableFromAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas) =>
        SliceBy(projectDatas, d => d.AllTypes);

    protected override Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] chunk, CancellationToken token)
    {
        foreach (var baseSymbol in AnalyzerState.UsedAsAssignableFrom)
        {
            foreach (var type in chunk)
            {
                if (token.IsCancellationRequested) break;

                if (type.AllInterfaces.Any(e => e.EqualsTo(baseSymbol)) ||
                    type.InheritsFromOrEquals(baseSymbol))
                {
                    projectData.AddUsed(type);
                }
            }
        }

        AddProgress(chunk.Length, projectData);

        return Task.CompletedTask;
    }
}