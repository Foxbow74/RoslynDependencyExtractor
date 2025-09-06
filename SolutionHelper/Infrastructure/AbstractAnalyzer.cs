namespace SolutionHelper.Infrastructure;

public abstract class AbstractAnalyzer: IAnalyzer
{
    public bool InOther { get; protected set; }
    
    public abstract Task Process(AnalyzerProjectData projectData, CancellationToken token);
}

public abstract class AbstractAnalyzerEx<T>: IAnalyzerEx
{
    public const int ChunkSize = 50;

    public float Total { get; protected set; }

    public int Current { get; protected set; }

    public int Pages { get; protected set; }
    
    public bool InOther { get; protected set; }

    public void Init(IEnumerable<AnalyzerProjectData> projectDatas, CancellationToken token)
    {
        Portions = SlicePortions(projectDatas).ToList();
        Pages = Portions.Count;
        Total = Portions.Sum(e=>e.Item2.Length);
        Current = 0;
    }

    protected abstract IEnumerable<(AnalyzerProjectData, T[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas);

    protected IEnumerable<(AnalyzerProjectData, T[])> SliceBy(IEnumerable<AnalyzerProjectData> projectDatas, Func<AnalyzerProjectData, IEnumerable<T>> selector)
    {
        foreach (var data in projectDatas)
        {
            foreach (var chunk in selector(data).Chunk(ChunkSize))
            {
                yield return (data, chunk);
            }
        }
    }

    public Task Process(int page, CancellationToken token)
    {
        var tuple = Portions[page];
        return Process(tuple.Item1, tuple.Item2, token);
    }

    protected abstract Task Process(AnalyzerProjectData data, T[] items, CancellationToken token);

    protected List<(AnalyzerProjectData, T[])> Portions { get; private set; }

    public bool AddProgress(int add, AnalyzerProjectData projectData)
    {
        Current += add;
        if (Current < Total)
        {
            projectData.HeaderedData?.Progress.Report($"({Current / Total:P1})");
            return false;
        }
        else
        {
            projectData.HeaderedData?.Progress.Report("");
            return true;
        }
    }
}

public interface IAnalyzer
{
    bool InOther { get; }
}

public interface IAnalyzerEx : IAnalyzer
{
    void Init(IEnumerable<AnalyzerProjectData> projectDatas, CancellationToken token);
    Task Process(int page, CancellationToken token);
    float Total { get; }
    int Current { get; }
    int Pages { get; }
}
