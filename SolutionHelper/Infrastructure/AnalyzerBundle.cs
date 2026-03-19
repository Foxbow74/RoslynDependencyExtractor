using SolutionHelper.Analyzers;
using SolutionHelper.Tabs;
using System.ComponentModel;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

/// <summary>
/// Группирует набор <see cref="AnalyzerWorkspaceData"/> для совместной подготовки и запуска анализаторов,
/// а также предоставляет агрегированное состояние готовности и доступности рабочих областей.
/// </summary>
public class AnalyzerBundle : NotifierBase
{
    public static int Degree { get; set; }

    static AnalyzerBundle()
    {
        Degree = Math.Max(2, Environment.ProcessorCount / 4 * 3);
    }

    public List<AnalyzerWorkspaceData> AnalyzerWorkspaceDatas { get; }

    public AnalyzerWorkspaceData CurrentData => AnalyzerWorkspaceDatas.First(e => e.IsTarget);

    public IEnumerable<AnalyzerWorkspaceData> OtherAnalyzerWorkspaceDatas => AnalyzerWorkspaceDatas.Where(e => !e.IsTarget);

    public bool IsReady => AnalyzerWorkspaceDatas.Select(e=>e.WorkspaceViewModel).All(e => e.IsReady);

    public bool Enabled => AnalyzerWorkspaceDatas.Select(e => e.WorkspaceViewModel).All(e => e.Enabled);

    public AnalyzerBundle(IEnumerable<AnalyzerWorkspaceData> datas)
    {
        AnalyzerWorkspaceDatas = datas.ToList();
        
        foreach (var analyzerData in AnalyzerWorkspaceDatas)
        {
            analyzerData.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
        }
    }

    private void OnWorkspaceViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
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

    public async Task RunAnalyzerAsync(IAnalyzerEx analyzer, CancellationToken token)
    {
        List<AnalyzerWorkspaceData> datas = [CurrentData];

        if (analyzer is not FinalReportGenerator)
        {
            datas.AddRange(OtherAnalyzerWorkspaceDatas);
        }

        foreach (var workspaceData in datas)
        {
            await RunAnalyzer(analyzer, token,workspaceData);
        }
    }

    private async Task RunAnalyzer(IAnalyzerEx analyzer, CancellationToken token, AnalyzerWorkspaceData workspaceData)
    {
        var sw = Stopwatch.StartNew();

        var usedTypesCount = AnalyzerState.UsedTypes.Count;
        var usedMembersCount = AnalyzerState.UsedMembers.Count;

        var lst = workspaceData.AnalyzedProjects.Where(e => !e.IsAnalyzerDone(analyzer)).ToList();

        analyzer.Init(lst, token);

        await Parallel.ForEachAsync(Enumerable.Range(0, analyzer.Pages), new ParallelOptions { MaxDegreeOfParallelism = Degree, CancellationToken = token }, async (i, ct) =>
        {
            await analyzer.Process(i, ct);
        });

        lst.ForEach(p=>p.SetAnalyzerDone(analyzer));

        var usedTypesFound = AnalyzerState.UsedTypes.Count - usedTypesCount;
        var usedMembersFound = AnalyzerState.UsedMembers.Count - usedMembersCount;
        
        if (sw.Elapsed.TotalSeconds >= 1 || usedMembersFound>0 || usedTypesCount>0)
        {
            Trace.WriteLine($"{analyzer.Name}, {workspaceData.WorkspaceViewModel.Title}, takes {sw.Elapsed.TotalHours:00}:{sw.Elapsed.Minutes:00}:{sw.Elapsed.Seconds:00}, found {usedTypesFound} types, {usedMembersFound} members");
        }
    }
}