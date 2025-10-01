using System.Collections.Concurrent;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

public abstract class AbstractAnalyzerEx<T>: IAnalyzerEx
{
    private List<(AnalyzerProjectData, T[])>? _portions;

    private readonly Stopwatch _sw = Stopwatch.StartNew();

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

        _portions = SlicePortions(lst).ToList();
        Pages = _portions.Count;
        foreach (var data in lst)
        {
            _total[data] = _portions.Where(e=>e.Item1==data).Sum(e => e.Item2.Length);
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

    public async Task Process(int page, CancellationToken token)
    {
        var (projectData, slice)= _portions![page];
        await Process(projectData, slice, token);
        _current[projectData] += slice.Length;

        if (_sw.ElapsedMilliseconds > 1000 * 2)
        {
            _sw.Restart();
            Trace.WriteLine(Name + " " + projectData.Name + " " + _current[projectData] + "/" + _total[projectData]);
        }
    }

    protected abstract Task Process(AnalyzerProjectData data, T[] items, CancellationToken token);
}