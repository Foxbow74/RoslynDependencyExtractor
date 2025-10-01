using System.Collections.Concurrent;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

public abstract class AbstractAnalyzerEx<T>: IAnalyzerEx
{


    public const int ChunkSize = 100;

    private readonly ConcurrentDictionary<AnalyzerProjectData, float> _total = [];

    private readonly ConcurrentDictionary<AnalyzerProjectData, int> _current = [];

    public int Pages { get; protected set; }

    public virtual string Name => GetType().Name;

    public void Init(IEnumerable<AnalyzerProjectData> projectDatas, CancellationToken token)
    {
        var lst = projectDatas.ToList();
        foreach (var data in lst)
        {
            _current[data] = 0;
        }

        Portions = SlicePortions(lst).ToList();
        Pages = Portions.Count;
        foreach (var data in lst)
        {
            _total[data] = Portions.Where(e=>e.Item1==data).Sum(e => e.Item2.Length);
        }
    }

    protected abstract IEnumerable<(AnalyzerProjectData, T[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas);

    protected IEnumerable<(AnalyzerProjectData, T[])> SliceBy(IEnumerable<AnalyzerProjectData> projectDatas, Func<AnalyzerProjectData, IEnumerable<T>> selector, int size = ChunkSize)
    {
        foreach (var data in projectDatas)
        {
            foreach (var chunk in selector(data).Chunk(size))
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

    private static Stopwatch _sw = Stopwatch.StartNew();

    public bool AddProgress(int add, AnalyzerProjectData projectData)
    {
        _current[projectData] += add;
        
        if(_sw.ElapsedMilliseconds > 1000*2)
        {
            _sw.Restart();
            Trace.WriteLine(Name + " " + projectData.Name + " " + _current[projectData] + "/" + _total[projectData]);
        }

        if (_current[projectData] < _total[projectData])
        {
        //    //projectData.HeaderedData?.Progress.Report($"({_current[projectData] / _total[projectData]:P1})");
            return false;
        }
        else
        {
        //    projectData.HeaderedData?.Progress.Report("");
            return true;
        }
    }
}