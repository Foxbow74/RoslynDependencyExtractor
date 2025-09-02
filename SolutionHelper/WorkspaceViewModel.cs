using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;

namespace SolutionHelper;

public class WorkspaceViewModel : AbstractNotifier
{
    readonly Dictionary<Project, Compilation> _compilations = new();
    private readonly ЗагруженоTabViewModel _загружено;

    public int ProjectPercent
    {
        get => _projectPercent;
        private set
        {
            if (value == _projectPercent) return;
            _projectPercent = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(Title));
        }
    }

    private bool _isMarked = true;
    private bool _enabled;
    private bool _deleted;
    private int _projectPercent = -1;

    public WorkspaceViewModel(ЗагруженоTabViewModel загружено, MSBuildWorkspace workspace, string fileName,
        MainWindow mainWindow)
    {
        _загружено = загружено;

        DeleteCommand = new RelayCommand(_ => ExecuteDeleteCommand());
        СлепокCommand = new RelayCommand(_ => ExecuteСлепокCommand(), _ => Enabled);

        Workspace = workspace;
        FileName = fileName;
        MainWindow = mainWindow;
        Workspace.OpenSolutionAsync(fileName).ContinueWith(_ =>
        {
            СлепокCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
            Brush = Brushes.Black;
            Enabled = true;
            OnPropertyChanged(nameof(Brush));
        }, TaskScheduler.FromCurrentSynchronizationContext())
        .ContinueWith(_=> Prepare(new Progress<string>(UpdateProgress)));
    }

    private void UpdateProgress(string s)
    {
        OnPropertyChanged(nameof(Title));
    }

    public RelayCommand СлепокCommand { get; }

    public RelayCommand DeleteCommand { get; }

    public Brush Brush { get; set; } = Brushes.DarkGray;

    public MainWindow MainWindow { get; }

    public MSBuildWorkspace Workspace { get; }

    public string Name => Path.GetFileName(FileName);
    
    public bool Enabled
    {
        get => _enabled;
        private set => SetValue(ref _enabled, value);
    }

    public bool IsReady => ProjectPercent == 100;

    public string Title
    {
        get
        {
            if (ProjectPercent<0)
            {
                return $"{Name} (загрузка...)";
            }
            else if (IsReady)
            {
                return Name;
            }
            else if (ProjectPercent == 0)
            {
                return $"{Name} (компиляция...)";
            }
            return $"{Name} (компиляция {ProjectPercent}%)";
        }
    }

    public override string? ToString() => Name;

    public string FileName { get; }

    public string GetRelativePath(string fileName) => Path.GetRelativePath(FileName, fileName);

    public bool IsMarked
    {
        get => _isMarked;
        set => SetValue(ref _isMarked, value);
    }

    private void ExecuteСлепокCommand()
    {
        MainWindow.Tabs.Add(new СлепокTabViewModel(this));
    }

    private void ExecuteDeleteCommand()
    {
        _deleted = true;
        foreach (var tabViewModel in MainWindow.Tabs.OfType<AbstractWorkTabViewModel>().ToList())
        {
            if (tabViewModel.WorkspaceViewModel == this)
            {
                MainWindow.Tabs.Remove(tabViewModel);
            }
        }

        Workspace.Dispose();

        _загружено.Remove(this);
    }

    public async Task Prepare(IProgress<string>? progress)
    {
        var solution = Workspace.CurrentSolution;

        var projectTotal = solution.Projects.Count();
        var projectCurrent = 0;
        ProjectPercent = Math.Max(0, ProjectPercent);

        progress?.Report(Title);

        foreach (var project in solution.Projects)
        {
            if (_deleted) return;
            if (_compilations.ContainsKey(project)) continue;

            var compilation = await project.GetCompilationAsync();

            projectCurrent++;
            var projectPercentTemp = (int)((projectCurrent / (double)projectTotal) * 100);
            if (projectPercentTemp != ProjectPercent)
            {
                ProjectPercent = projectPercentTemp;
                progress?.Report(Title);
            }

            if (compilation == null) continue;
            _compilations[project] = compilation;
        }

        ProjectPercent = 100;
    }

    public Compilation GetCompilation(Project project)
    {
        Debug.Assert(project != null);
        Debug.Assert(_compilations != null);
        return _compilations[project];
    }
}