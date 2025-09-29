namespace SolutionHelper.Infrastructure;

public interface IAnalyzerEx
{
    void Init(IEnumerable<AnalyzerProjectData> projectDatas, CancellationToken token);
    Task Process(int page, CancellationToken token);
    int Pages { get; }
    string Name { get; }
}