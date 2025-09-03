using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public class HeaderedData : AbstractNotifier
{
    private readonly List<AnalyzerWorkspaceData> _otherAnalyzerWorkspaceDatas;
    private readonly Stopwatch _logStopwatch = Stopwatch.StartNew();

    public Dispatcher Dispatcher { get; private set; } = Dispatcher.CurrentDispatcher;

    public HeaderedData(AnalyzerProjectData projectProjectData, List<AnalyzerWorkspaceData> otherAnalyzerWorkspaceDatas)
    {
        _otherAnalyzerWorkspaceDatas = otherAnalyzerWorkspaceDatas;
        ProjectData = projectProjectData;
        Title = projectProjectData.Name;
        Progress = new Progress<string>(UpdateState);

        projectProjectData.HeaderedData = this;
    }

    public AnalyzerProjectData ProjectData { get; }

    private void UpdateState(string s)
    {
        ProgressString = s;
        if (s=="" || _logStopwatch.Elapsed.Milliseconds > 100)
        {
            _logStopwatch.Restart();
            Dispatcher.BeginInvoke(() =>
            {
                OnPropertyChanged(nameof(ProgressString));
            }, DispatcherPriority.Render);
        }
    }

    public string Title { get; }

    public string State { get; private set; }

    public string ProgressString { get; private set; }

    public ObservableCollection<UnusedVM> Results { get; } = [];

    public IProgress<string> Progress { get; }

    public bool IsEmpty { get; set; } = false;

    public void UpdateState()
    {
        var unusedMembersCount = 0;
        foreach (var member in ProjectData.AllMembers)
        {
            if (!GlobalInfo.UsedMembers.Contains(member))
            {
                unusedMembersCount++;
            }
        }

        var unusedMembersCount1 = ProjectData.AllMembers.Except(GlobalInfo.UsedMembers).Count();

        if (unusedMembersCount != unusedMembersCount1)
        {
            Debugger.Break();
        }
        
        var unusedTypesCount = ProjectData.AllTypes.Except(GlobalInfo.UsedTypes).Count();

        Dispatcher.BeginInvoke(() =>
        {
            State = $"{unusedTypesCount}/{unusedMembersCount}/{ProjectData.UseOther.Count}";
            OnPropertyChanged(nameof(State));
        }, DispatcherPriority.ApplicationIdle);

        IsEmpty = unusedTypesCount == 0 && unusedMembersCount == 0 && ProjectData.UseOther.Count == 0;
    }

    public void Report()
    {
        UpdateState();

        Dispatcher.Invoke(() =>
        {
            ProgressString = "";

            List<UnusedVM> vms = [];

            foreach (var symbol in ProjectData.AllTypes.Except(GlobalInfo.UsedTypes))
            {
                vms.Add(new UnusedVM(symbol, ""));
            }

            foreach (var symbol in ProjectData.AllMembers.ToList())
            {
                if (GlobalInfo.UsedMembers.Contains(symbol))
                {
                    continue;
                }

                vms.Add(new UnusedVM(symbol, ""));
            }

            foreach (var pair in ProjectData.UseOther)
            {
                foreach (var solution in pair.Value)
                {
                    vms.Add(new UnusedVM(pair.Key, "используется в " + Path.GetFileName(solution.FilePath)));
                }
            }

            var sorted = vms
                .OrderBy(r => !string.IsNullOrEmpty(r.Add)) // пустой Add сначала
                .ThenBy(r => r.Kind != SymbolKind.NamedType) // типы сначала
                .ThenBy(r => r.Kind != SymbolKind.Field) // затем поля
                .ThenBy(r => r.Kind != SymbolKind.Property) // затем свойства
                .ThenBy(r => r.Kind != SymbolKind.Method) // затем методы
                .ThenBy(r => r.Symbol)
                .ToList();

            Results.Clear();
            foreach (var item in sorted)
            {
                Results.Add(item);
            }

            OnPropertyChanged(nameof(Progress));
            OnPropertyChanged(nameof(Results));

        });
    }
}