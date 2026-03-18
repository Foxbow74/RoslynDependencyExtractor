using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class FinalReportGenerator : AbstractAnalyzerEx<int>
{
    public override string Name => "Final Report";

    protected override IEnumerable<(AnalyzerProjectData, int[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas.Where(e=>e.Data.IsTarget), _ => [1]);
    }

    protected override Task Process(AnalyzerProjectData projectData, int[] items, CancellationToken token)
    {
        projectData.ProjectDataHierarchyItem?.Report();
        return Task.CompletedTask;
    }
}