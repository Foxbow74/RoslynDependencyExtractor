using Microsoft.CodeAnalysis;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using SolutionHelper.Analyzers;

namespace SolutionHelper.Infrastructure;

public class AnalyzerData : AbstractNotifier
{
    public WorkspaceViewModel WorkspaceViewModel { get; }

    public List<AnalyzerData> OtherAnalyzerDatas { get; set; } = [];

    public IEnumerable<AnalyzerData> AllAnalyzerDatas => new[] { this }.Concat(OtherAnalyzerDatas);

    public ConcurrentSymbolHashSet<ISymbol> AllMembers { get; set; } = new();

    public bool IsReady => AllAnalyzerDatas.Select(e=>e.WorkspaceViewModel).All(e => e.IsReady);

    public bool Enabled => AllAnalyzerDatas.Select(e => e.WorkspaceViewModel).All(e => e.Enabled);

    public ObservableCollection<AnalyzerProjectData> AnalyzedProjects { get; } = [];

    public IEnumerable<AnalyzerProjectData> OtherProjects => OtherAnalyzerDatas.SelectMany(e => e.AnalyzedProjects).Distinct();
    
    public Solution Solution => WorkspaceViewModel.Workspace.CurrentSolution;

    public AnalyzerData(WorkspaceViewModel workspaceViewModel)
    {
        WorkspaceViewModel = workspaceViewModel;
        WorkspaceViewModel.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
    }

    public AnalyzerData(WorkspaceViewModel workspaceViewModel, IEnumerable<AnalyzerData> datas) :this(workspaceViewModel)
    {
        OtherAnalyzerDatas = datas.ToList();
        
        foreach (var analyzerData in OtherAnalyzerDatas)
        {
            analyzerData.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
        }
    }
    
    public Compilation GetCompilation(Project project)
    {
        if (WorkspaceViewModel.Workspace.CurrentSolution == project.Solution)
            return WorkspaceViewModel.GetCompilation(project);
        
        foreach (var workspaceViewModel in OtherAnalyzerDatas.Select(e=>e.WorkspaceViewModel))
        {
            if (workspaceViewModel.Workspace.CurrentSolution == project.Solution)
                return workspaceViewModel.GetCompilation(project);
        }

        throw new NotImplementedException();
    }

    private void OnWorkspaceViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is WorkspaceViewModel vm)
        {
            if (e.PropertyName == nameof(WorkspaceViewModel.Enabled))
            {
                OnPropertyChanged(nameof(Enabled));
            }

            if (e.PropertyName == nameof(WorkspaceViewModel.IsReady))
            {
                OnPropertyChanged(nameof(IsReady));
            }
        }

        if (sender is AnalyzerData ad)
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
        WorkspaceViewModel.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
        foreach (var analyzerData in OtherAnalyzerDatas)
        {
            analyzerData.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
        }
    }

    public void Prepare()
    {
        AnalyzedProjects.Clear();

        var slnPath = WorkspaceViewModel.FileName;
        var slnProjectPaths = File.ReadAllLines(slnPath)
            .Where(line => line.StartsWith("Project("))
            .Select(line =>
            {
                var match = Regex.Match(line, @"""[^""]+"",\s*""([^""]+\.csproj)""");
                return match.Success ? match.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar) : null;
            })
            .Where(path => path != null)
            .Select(path => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(slnPath)!, path!)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var group in Solution.Projects.GroupBy(e => Path.GetFileNameWithoutExtension(e.FilePath)))
        {
            var projects = group.ToList();
            if (!string.IsNullOrEmpty(projects[0].FilePath) &&
                slnProjectPaths.Contains(Path.GetFullPath(projects[0].FilePath!)))
            {
                AnalyzedProjects.Add(new AnalyzerProjectData(this, group.Key, group));
            }
            else
            {
                Debugger.Break();
            }
        }
    }

    public async Task ProcessAnalyzer(IAnalyzer analyzer, IProgress<(IAnalyzer, string)> progress, CancellationToken token)
    {
        var sw = Stopwatch.StartNew();

        var degree = Math.Max(2, Environment.ProcessorCount - 1);

        var percent = 0;

        if (analyzer is AbstractAnalyzer aa)
        {
            var current = 0;
            foreach (var projectData in AnalyzedProjects)
            {
                projectData.HeaderedData.Progress.Report("(wait...)");
                await Task.Yield();
            }

            var total = AnalyzedProjects.Count;
            progress.Report((analyzer, $"begin: {total} projects"));
            await Task.Yield();

            await Parallel.ForEachAsync(AnalyzedProjects, new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = token }, async (projectData, ct) =>
            {
                if (ct.IsCancellationRequested) return;

                projectData.HeaderedData.Progress.Report("(process...)");

                await aa.Process(projectData, ct);

                Interlocked.Increment(ref current);

                if (analyzer is not FinalReport)
                {
                    projectData.HeaderedData.Progress.Report("");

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
            if (aae is IOtherAnalyzer)
            {
                aae.Init(OtherProjects, token);
            }
            else
            {
                aae.Init(AnalyzedProjects, token);
            }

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