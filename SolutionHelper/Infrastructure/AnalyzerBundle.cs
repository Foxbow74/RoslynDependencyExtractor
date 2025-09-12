using System.ComponentModel;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

public class AnalyzerBundle : NotifierBase
{
    private readonly int _degree;
    public List<AnalyzerWorkspaceData> AnalyzerWorkspaceDatas { get; }

    public AnalyzerWorkspaceData CurrentData { get; set; }

    public IEnumerable<AnalyzerWorkspaceData> OtherAnalyzerWorkspaceDatas => AnalyzerWorkspaceDatas.Where(e => e != CurrentData);

    public bool IsReady => AnalyzerWorkspaceDatas.Select(e=>e.WorkspaceViewModel).All(e => e.IsReady);

    public bool Enabled => AnalyzerWorkspaceDatas.Select(e => e.WorkspaceViewModel).All(e => e.Enabled);

    public AnalyzerBundle(IEnumerable<AnalyzerWorkspaceData> datas)
    {
        _degree = Math.Max(2, Environment.ProcessorCount / 2);
        
        AnalyzerWorkspaceDatas = datas.ToList();
        CurrentData = AnalyzerWorkspaceDatas.First();
        CurrentData.Selected = true;

        foreach (var analyzerData in AnalyzerWorkspaceDatas)
        {
            analyzerData.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
        }
    }

    private void OnWorkspaceViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is AnalyzerWorkspaceData wsd)
        {
            if (e.PropertyName == nameof(Enabled))
            {
                OnPropertyChanged(nameof(Enabled));
            }

            if (e.PropertyName == nameof(IsReady))
            {
                OnPropertyChanged(nameof(IsReady));
            }

            if (e.PropertyName == nameof(AnalyzerWorkspaceData.Selected) && wsd.Selected)
            {
                CurrentData = wsd;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        foreach (var analyzerData in AnalyzerWorkspaceDatas)
        {
            analyzerData.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
        }
    }

    public void Prepare()
    {
        foreach (var data in AnalyzerWorkspaceDatas)
        {
            data.Prepare();
        }
    }

    public async Task RunAnalyzerAsync(IAnalyzerEx analyzer, IProgress<(IAnalyzerEx, string)> progress, CancellationToken token)
    {
        var sw = Stopwatch.StartNew();

        var projects = CurrentData.AnalyzedProjects.Where(e=>e.SetAnalyzerDone(analyzer)).ToList();
        if (analyzer.InOther)
        {
            projects = OtherAnalyzerWorkspaceDatas.SelectMany(d => d.AnalyzedProjects).Where(e => e.SetAnalyzerDone(analyzer)).ToList();
        }
        
        analyzer.Init(projects, token);

        progress.Report((analyzer, $"begin {sw.Elapsed.TotalHours:00}:{sw.Elapsed.Minutes:00}:{sw.Elapsed.Seconds:00}"));

        await Parallel.ForEachAsync(Enumerable.Range(0, analyzer.Pages), new ParallelOptions { MaxDegreeOfParallelism = _degree, CancellationToken = token }, async (i, ct) =>
        {
            await ProcessAnalyzerExAsync(analyzer, progress, ct, i);
        });
        
        progress.Report((analyzer, $"finished: {sw.Elapsed.TotalHours:00}:{sw.Elapsed.Minutes:00}:{sw.Elapsed.Seconds:00}"));
    }

    private static async Task ProcessAnalyzerExAsync(IAnalyzerEx analyzer, IProgress<(IAnalyzerEx, string)> progress, CancellationToken token, int i)
    {
        await analyzer.Process(i, token);
            //progress.Report((analyzer, $"process: {analyzer.Current}/{analyzer.Total}"));
    }
}