using SolutionHelper.Analyzers;
using System.ComponentModel;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

public class AnalyzerBundle : NotifierBase
{
    public List<AnalyzerWorkspaceData> AnalyzerWorkspaceDatas { get; }

    public AnalyzerWorkspaceData CurrentData { get; set; }

    public IEnumerable<AnalyzerWorkspaceData> OtherAnalyzerWorkspaceDatas => AnalyzerWorkspaceDatas.Where(e => e != CurrentData);

    public bool IsReady => AnalyzerWorkspaceDatas.Select(e=>e.WorkspaceViewModel).All(e => e.IsReady);

    public bool Enabled => AnalyzerWorkspaceDatas.Select(e => e.WorkspaceViewModel).All(e => e.Enabled);

    public AnalyzerBundle(IEnumerable<AnalyzerWorkspaceData> datas)
    {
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

    public async Task RunAnalyzerAsync(IAnalyzer analyzer, IProgress<(IAnalyzer, string)> progress, CancellationToken token)
    {
        var sw = Stopwatch.StartNew();

        var degree = Math.Max(2, Environment.ProcessorCount - 2);

        var percent = 0;

        var projects = CurrentData.AnalyzedProjects.Where(e=>e.SetAnalyzerDone(analyzer)).ToList();
        if (analyzer.InOther)
        {
            projects = OtherAnalyzerWorkspaceDatas.SelectMany(d => d.AnalyzedProjects).Where(e => e.SetAnalyzerDone(analyzer)).ToList();
        }
        
        if (analyzer is AbstractAnalyzer aa)
        {
            var current = 0;
            foreach (var projectData in projects)
            {
                projectData.HeaderedData?.Progress.Report("(wait...)");
            }

            var total = projects.Count;
            progress.Report((analyzer, $"begin: {total} projects"));

            await Parallel.ForEachAsync(projects, new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = token }, async (projectData, ct) =>
            {
                Interlocked.Increment(ref current);
                await ProcessAnalyzerAsync(aa, projectData, ct);
                
                if (analyzer is not FinalReportGenerator)
                {
                    projectData.HeaderedData?.Progress.Report("");
                }
            });
        }
        else if (analyzer is IAnalyzerEx aae)
        {
            aae.Init(projects, token);

            progress.Report((analyzer, $"begin {aae.Total}"));

            await Parallel.ForEachAsync(Enumerable.Range(0, aae.Pages), new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = token }, async (i, ct) =>
            {
                await ProcessAnalyzerExAsync(aae, progress, ct, i);
            });
        }
        else
        {
            throw new NotImplementedException();
        }

        progress.Report((analyzer, $"finished: {sw.Elapsed.TotalHours:00}:{sw.Elapsed.Minutes:00}:{sw.Elapsed.Seconds:00}"));
    }

    private static async Task ProcessAnalyzerAsync(AbstractAnalyzer analyzer, AnalyzerProjectData projectData, CancellationToken token)
    {
        await analyzer.Process(projectData, token);

    }

    private static async Task ProcessAnalyzerExAsync(IAnalyzerEx analyzer, IProgress<(IAnalyzer, string)> progress, CancellationToken token, int i)
    {
        await analyzer.Process(i, token);
        progress.Report((analyzer, $"process: {analyzer.Current}/{analyzer.Total}"));
    }
}