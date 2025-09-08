using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class FinalReportGenerator : AbstractAnalyzerEx<int>
{
    protected override IEnumerable<(AnalyzerProjectData, int[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, _ => new int[]{1});
    }

    protected override Task Process(AnalyzerProjectData projectData, int[] items, CancellationToken token)
    {
        projectData.HeaderedData?.Report();
        return Task.CompletedTask;
    }
}