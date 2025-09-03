using Microsoft.CodeAnalysis;
using SolutionHelper.Analyzers;
using System.ComponentModel;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

public class AnalyzerData : AbstractNotifier
{
    public AnalyzerWorkspaceData CurentData { get; }

    public List<AnalyzerWorkspaceData> OtherAnalyzerWorkspaceDatas { get; set; } = [];

    public IEnumerable<AnalyzerWorkspaceData> AllAnalyzerWorkspaceDatas => new[] { CurentData }.Concat(OtherAnalyzerWorkspaceDatas);

    public bool IsReady => AllAnalyzerWorkspaceDatas.Select(e=>e.WorkspaceViewModel).All(e => e.IsReady);

    public bool Enabled => AllAnalyzerWorkspaceDatas.Select(e => e.WorkspaceViewModel).All(e => e.Enabled);

    public AnalyzerData(AnalyzerWorkspaceData current, IEnumerable<AnalyzerWorkspaceData> other)
    {
        CurentData = current;
        OtherAnalyzerWorkspaceDatas = other.ToList();
        
        foreach (var analyzerData in AllAnalyzerWorkspaceDatas)
        {
            analyzerData.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
        }
    }
    
    public Compilation GetCompilation(Project project)
    {
        foreach (var data in AllAnalyzerWorkspaceDatas)
        {
            if (data.Solution == project.Solution)
                return data.GetCompilation(project);
        }

        throw new NotImplementedException();
    }

    private void OnWorkspaceViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is AnalyzerWorkspaceData ad)
        {
            if (e.PropertyName == nameof(Enabled))
            {
                OnPropertyChanged(nameof(Enabled));
            }

            if (e.PropertyName == nameof(IsReady))
            {
                OnPropertyChanged(nameof(IsReady));
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        foreach (var analyzerData in AllAnalyzerWorkspaceDatas)
        {
            analyzerData.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
        }
    }

    public void Prepare()
    {
        foreach (var data in AllAnalyzerWorkspaceDatas)
        {
            data.Prepare();
        }
    }

    public async Task ProcessAnalyzer(IAnalyzer analyzer, IProgress<(IAnalyzer, string)> progress, CancellationToken token)
    {
        var sw = Stopwatch.StartNew();

        var degree = Math.Max(2, Environment.ProcessorCount - 1);

        var percent = 0;

        var projects = CurentData.AnalyzedProjects.Where(e=>e.AnalyzersDone.Add(analyzer.GetType())).ToList();
        if (analyzer.InOther)
        {
            projects = OtherAnalyzerWorkspaceDatas.SelectMany(d => d.AnalyzedProjects).Where(e => e.AnalyzersDone.Add(analyzer.GetType())).ToList();
        }
        
        if (analyzer is AbstractAnalyzer aa)
        {
            var current = 0;
            foreach (var projectData in projects)
            {
                projectData.HeaderedData?.Progress.Report("(wait...)");
                await Task.Yield();
            }

            var total = projects.Count;
            progress.Report((analyzer, $"begin: {total} projects"));
            await Task.Yield();

            await Parallel.ForEachAsync(projects, new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = token }, async (projectData, ct) =>
            {
                if (ct.IsCancellationRequested) return;

                projectData.HeaderedData?.Progress.Report("(process...)");

                await aa.Process(projectData, ct);

                Interlocked.Increment(ref current);

                if (analyzer is not FinalReport)
                {
                    projectData.HeaderedData?.Progress.Report("");

                    var temp = (int)(current / (double)total * 100);
                    if (temp != percent)
                    {
                        percent = temp;
                        progress.Report((analyzer, $"process: {percent}% ({current}/{total})"));
                    }
                }
            });
        }
        else if (analyzer is IAnalyzerEx aae)
        {
            aae.Init(projects, token);

            progress.Report((analyzer, $"begin {aae.Total}"));
            await Task.Yield();

            await Parallel.ForEachAsync(Enumerable.Range(0, aae.Pages), new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = token }, async (i, ct) =>
            {
                await ProcessAnalyzerEx(aae, progress, ct, i);
            });
        }
        else
        {
            throw new NotImplementedException();
        }

        progress.Report((analyzer, $"finished: {sw.Elapsed.TotalHours:00}:{sw.Elapsed.Minutes:00}:{sw.Elapsed.Seconds:00}"));
        await Task.Yield();
    }

    private static async Task ProcessAnalyzerEx(IAnalyzerEx analyzer, IProgress<(IAnalyzer, string)> progress, CancellationToken token, int i)
    {
        await analyzer.Process(i, token);
        progress.Report((analyzer, $"process: {analyzer.Current}/{analyzer.Total}"));
    }
}