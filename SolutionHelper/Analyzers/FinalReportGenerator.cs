using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class FinalReportGenerator : AbstractAnalyzer
{
    public override async Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        projectData.HeaderedData?.Report();
    }
}