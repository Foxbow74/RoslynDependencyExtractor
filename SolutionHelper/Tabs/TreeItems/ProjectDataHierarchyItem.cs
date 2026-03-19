using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs.TreeItems;

public class ProjectDataHierarchyItem : AbstractHierarchyItem
{
    private readonly AnalyzerProjectData _projectData;
    
    public ProjectDataHierarchyItem(AbstractHierarchyItem? parent, AnalyzerProjectData projectData)
    {
        _projectData = projectData;
        FullPath = projectData.FilePath;
        Parent = parent;
        ProjectData = projectData;
        Progress = new Progress<string>(EnqueueTick);
    }
    
    public Dispatcher Dispatcher { get; } = Dispatcher.CurrentDispatcher;
    
    public ObservableCollection<UnusedSymbolViewModel> Results { get; } = [];

    public IProgress<string> Progress { get; }

    public AnalyzerProjectData ProjectData { get; }

    public override int SortOrder => 1;

    public override string Name => _projectData.Name;

    public override bool IsEmpty => Results.Count==0;

    //public string State { get; set; }

    //public string ProgressString { get; set; }

    public override int UnusedFields => Results.Count(e => e.Kind == SymbolKind.Field);

    public override int UnusedProps => Results.Count(e => e.Kind == SymbolKind.Property);

    public override int UnusedMethods => Results.Count(e => e.Kind == SymbolKind.Method);

    public override int UnusedTypes => Results.Count(e => e.Kind == SymbolKind.NamedType);

    public void UpdateState()
    {
        var unusedMembersCount = ProjectData.AllMembers.Except(AnalyzerState.UsedMembers).Count();

        var unusedMembersCount1 = ProjectData.AllMembers.Except(AnalyzerState.UsedMembers).Count();

        if (unusedMembersCount != unusedMembersCount1)
        {
            Trace.TraceWarning(
                $"HeaderedData.UpdateState: Non-deterministic unused member counts detected for project '{ProjectData.Name}'. " +
                $"First pass={unusedMembersCount}, second pass={unusedMembersCount1}. Using the first computed value.");
        }

        //var unusedTypesCount = ProjectData.AllTypes.Except(AnalyzerState.UsedTypes).Count();

        //State = $"{unusedTypesCount:N0}/{unusedMembersCount:N0}/{ProjectData.UseOther.Count:N0}";
        //OnPropertyChanged(nameof(State));

        OnUnusedChanged();

        //_isEmpty = unusedTypesCount == 0 && unusedMembersCount == 0 && ProjectData.UseOther.Count == 0;
    }

    public void Report()
    {
        Dispatcher.BeginInvoke(() =>
        {
            //ProgressString = "";

            List<UnusedSymbolViewModel> vms = [];

            foreach (var symbol in ProjectData.AllTypes.Except(AnalyzerState.UsedTypes))
            {
                vms.Add(new UnusedSymbolViewModel(symbol, ""));
            }

            foreach (var symbol in ProjectData.AllMembers.ToList())
            {
                if (AnalyzerState.UsedMembers.Contains(symbol))
                {
                    continue;
                }

                vms.Add(new UnusedSymbolViewModel(symbol, ""));
            }

            foreach (var pair in ProjectData.UseOther)
            {
                foreach (var solution in pair.Value)
                {
                    vms.Add(new UnusedSymbolViewModel(pair.Key, "используется в " + Path.GetFileName(solution.FilePath)));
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

            UpdateState();
        });
    }

    private void EnqueueTick(string obj)
    {

    }
}