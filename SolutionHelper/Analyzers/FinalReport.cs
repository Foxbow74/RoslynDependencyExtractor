using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class FinalReport : AbstractAnalyzer
{
    public override async Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        projectData.HeaderedData?.Report();
    }
}