using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;

namespace SolutionHelper.Tabs;

public class HeaderedData : NotifierBase, IHasTick
{
    public Dispatcher Dispatcher { get; } = Dispatcher.CurrentDispatcher;

    public HeaderedData(AnalyzerProjectData projectProjectData)
    {
        ProjectData = projectProjectData;
        Title = projectProjectData.Name;
        Progress = new Progress<string>(EnqueueTick);

        //projectProjectData.HeaderedData = this;
    }

    public AnalyzerProjectData ProjectData { get; }

    private void EnqueueTick(string s)
    {
        ProgressString = s;
        AnalyzerState.EnqueueTick(this);
    }

    public string Title { get; }

    public string State { get; private set; }

    public string ProgressString { get; private set; }

    public ObservableCollection<UnusedSymbolViewModel> Results { get; } = [];

    public IProgress<string> Progress { get; }

    public bool IsEmpty { get; set; } = false;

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
        
        var unusedTypesCount = ProjectData.AllTypes.Except(AnalyzerState.UsedTypes).Count();

        State = $"{unusedTypesCount:N0}/{unusedMembersCount:N0}/{ProjectData.UseOther.Count:N0}";
        OnPropertyChanged(nameof(State));
    
        IsEmpty = unusedTypesCount == 0 && unusedMembersCount == 0 && ProjectData.UseOther.Count == 0;
    }

    public void Report()
    {
        Dispatcher.BeginInvoke(() =>
        {
            UpdateState();

            ProgressString = "";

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

        });
    }

    public void Tick()
    {
        OnPropertyChanged(nameof(ProgressString));
    }
}

public abstract class AbstractHierarchyItem : NotifierBase
{
    private AbstractHierarchyItem? _parent;

    public List<AbstractHierarchyItem> Children { get; } = new();

    public abstract string Name { get; }

    public string FullPath { get; set; }

    public virtual bool IsEmpty => Children.All(e => e.IsEmpty);

    public AbstractHierarchyItem? Parent
    {
        get => _parent;
        set
        {
            if (Equals(value, _parent)) return;

            if (_parent != null)
            {
                _parent.Children.Remove(this);
            }
            
            _parent = value;
            if (_parent != null)
            {
                _parent.Children.Add(this);
            }
            OnPropertyChanged();
        }
    }

    public void DeleteEmpty()
    {
        foreach (var item in Children.Where(e=>e.IsEmpty).ToList())
        {
            Children.Remove(item);
        }
    }
}

public class DirectoryHierarchyItem : AbstractHierarchyItem
{
    public override string Name => Parent == null ? Path.GetFileName(FullPath) : FullPath.Substring(Parent.FullPath.Length + 1);
}

public class ProjectDataHierarchyItem : AbstractHierarchyItem
{
    private readonly AnalyzerProjectData _projectData;
    private bool _isEmpty;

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
    
    public override string Name => _projectData.Name;

    public override bool IsEmpty => Results.Count==0;

    public string State { get; set; }

    public string ProgressString { get; set; }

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

        var unusedTypesCount = ProjectData.AllTypes.Except(AnalyzerState.UsedTypes).Count();

        State = $"{unusedTypesCount:N0}/{unusedMembersCount:N0}/{ProjectData.UseOther.Count:N0}";
        OnPropertyChanged(nameof(State));

        _isEmpty = unusedTypesCount == 0 && unusedMembersCount == 0 && ProjectData.UseOther.Count == 0;
    }

    public void Report()
    {
        Dispatcher.BeginInvoke(() =>
        {
            UpdateState();

            ProgressString = "";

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

        });
    }

    private void EnqueueTick(string obj)
    {

    }
}
