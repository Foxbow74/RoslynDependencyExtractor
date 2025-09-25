using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class PrepareDataAnalyzer : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public override string Name => "Add used for base types Analyzer";

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(
        IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override Task Process(
        AnalyzerProjectData projectData,
        INamedTypeSymbol[] chunk,
        CancellationToken token)
    {
        foreach (var symbol in chunk)
        {
            if (AnalyzerState.UsedTypes.Contains(symbol))
            {
                // Если тип используется, то добавляем все его базовые типы
                foreach (var type in symbol.BaseTypes())
                {
                    projectData.AddUsed(type);

                }
            }
        }
        return Task.CompletedTask;
    }
}