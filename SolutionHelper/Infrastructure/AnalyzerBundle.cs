using SolutionHelper.Analyzers;
using SolutionHelper.Tabs;
using System.ComponentModel;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

public class AnalyzerBundle : NotifierBase
{
    public static int Degree { get; set; }

    static AnalyzerBundle()
    {
        Degree = Math.Max(2, Environment.ProcessorCount / 3 * 2);
    }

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

    public async Task RunAnalyzerAsync(IAnalyzerEx analyzer, IProgress<(IAnalyzerEx, string)> progress, CancellationToken token)
    {
        List<AnalyzerWorkspaceData> datas = [CurrentData];

        if (analyzer is not FinalReportGenerator)
        {
            datas.AddRange(OtherAnalyzerWorkspaceDatas);
        }

        foreach (var workspaceData in datas)
        {
            await RunAnalizer(analyzer, token,workspaceData);
        }
    }

    private async Task RunAnalizer(IAnalyzerEx analyzer, CancellationToken token, AnalyzerWorkspaceData workspaceData)
    {
        var sw = Stopwatch.StartNew();

        var usedTypesCount = AnalyzerState.UsedTypes.Count;
        var usedMembersCount = AnalyzerState.UsedMembers.Count;

        var lst = workspaceData.AnalyzedProjects.Where(e => !e.IsAnalyzerDone(analyzer)).ToList();

        //foreach (var projectData in lst)
        //{
        //    projectData.HeaderedData?.Progress.Report($"(wait {analyzer.Name})");
        //}

        analyzer.Init(lst, token);

        await Parallel.ForEachAsync(Enumerable.Range(0, analyzer.Pages), new ParallelOptions { MaxDegreeOfParallelism = Degree, CancellationToken = token }, async (i, ct) =>
        {
            await ProcessAnalyzerExAsync(analyzer, ct, i);
        });

        lst.ForEach(p=>p.SetAnalyzerDone(analyzer));

        var usedTypesFound = AnalyzerState.UsedTypes.Count - usedTypesCount;
        var usedMembersFound = AnalyzerState.UsedMembers.Count - usedMembersCount;
        
        if (sw.Elapsed.TotalSeconds >= 1 || usedMembersFound>0 || usedTypesCount>0)
        {
            Trace.WriteLine($"{analyzer.Name}, {workspaceData.WorkspaceViewModel.Title}, takes {sw.Elapsed.TotalHours:00}:{sw.Elapsed.Minutes:00}:{sw.Elapsed.Seconds:00}, found {usedTypesFound} types, {usedMembersFound} members");
        }
    }

    private static async Task ProcessAnalyzerExAsync(IAnalyzerEx analyzer, CancellationToken token, int i)
    {
        try
        {
            await analyzer.Process(i, token);
        }
        catch (Exception e)
        {
            Trace.WriteLine(e);
            throw;
        }
    }
}