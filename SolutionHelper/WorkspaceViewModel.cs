using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Diagnostics;
using System.IO;
using Project = Microsoft.CodeAnalysis.Project;

namespace SolutionHelper;

public class WorkspaceViewModel : NotifierBase
{
    readonly Dictionary<Project, Compilation> _compilations = new();
    private readonly LoadedTabViewModel? _loadedTab;
    private bool _isMarked = false;
    private bool _enabled;
    private bool _deleted;
    private int _projectPercent = -1;
    private bool _loading;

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

    public WorkspaceViewModel(LoadedTabViewModel? loaded, MSBuildWorkspace workspace, string fileName, MainWindow? mainWindow)
    {
        _loadedTab = loaded;

        LoadCommand = new AsyncCommand(_ => ExecuteLoadCommand(), _ => !Enabled);
        DeleteCommand = new DelegateCommand(_ => ExecuteDeleteCommand(), _ => MainWindow != null && _loadedTab != null);
        СлепокCommand = new DelegateCommand(_ => ExecuteСлепокCommand(), _ => MainWindow != null && Enabled);
        SummaryCommand = new DelegateCommand(_ => mainWindow.ExecuteSummaryCommand(this), _ => MainWindow != null);

        Workspace = workspace;
        FileName = fileName;
        Directory = Path.GetDirectoryName(fileName)!;
        MainWindow = mainWindow;
    }

    private Task ExecuteLoadCommand()
    {
        return OpenSolutionAsync();
    }

    public AsyncCommand LoadCommand { get; set; }

    public List<Project> Projects { get; } = [];

    public async Task OpenSolutionAsync()
    {
        _loading = true;

        if (Projects.Count > 0)
        {
            throw new InvalidOperationException("Solution is already opened.");
        }

        await Workspace.OpenSolutionAsync(FileName);

        Projects.AddRange(Workspace.CurrentSolution.Projects);
        
        await Prepare();
    }

    private void UpdateProgress()
    {
        OnPropertyChanged(nameof(Title));
    }

    public DelegateCommand СлепокCommand { get; }

    public DelegateCommand SummaryCommand { get; }

    public DelegateCommand DeleteCommand { get; }

    public MainWindow? MainWindow { get; }

    public MSBuildWorkspace Workspace { get; }

    public string FileNameWithoutExtension => Path.GetFileNameWithoutExtension(FileName);
    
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
            if (!_loading)
            {
                return FileNameWithoutExtension;
            }

            if (ProjectPercent<0)
            {
                return $"{FileNameWithoutExtension} (loading ...)";
            }

            if (IsReady)
            {
                return FileNameWithoutExtension;
            }

            if (ProjectPercent == 0)
            {
                return $"{FileNameWithoutExtension} (compilation...)";
            }
            return $"{FileNameWithoutExtension} (compilation {ProjectPercent}%)";
        }
    }

    public override string ToString() => FileNameWithoutExtension;

    public string FileName { get; }
    
    public string Directory { get; }

    public string GetRelativePath(string fileName) => Path.GetRelativePath(FileName, fileName);

    public bool IsMarked
    {
        get => _isMarked;
        set => SetValue(ref _isMarked, value);
    }

    private void ExecuteСлепокCommand()
    {
        MainWindow!.Tabs.Add(new SnapshotTabViewModel(this));
    }

    private void ExecuteDeleteCommand()
    {
        _deleted = true;
        foreach (var tabViewModel in MainWindow!.Tabs.OfType<AbstractWorkTabViewModel>().ToList())
        {
            if (tabViewModel.WorkspaceViewModel == this)
            {
                MainWindow.Tabs.Remove(tabViewModel);
            }
        }

        Workspace.Dispose();

        _loadedTab!.Remove(this);
    }

    private async Task Prepare()
    {
        var projectList = Projects.ToList();
        var projectTotal = projectList.Count;
        var projectCurrent = 0;
        ProjectPercent = Math.Max(0, ProjectPercent);

        UpdateProgress();

        var projectsToCompile = projectList.Where(p => !_compilations.ContainsKey(p)).ToList();
        var tasks = projectsToCompile.Select(p => p.GetCompilationAsync()).ToList();

        for (var i = 0; i < projectsToCompile.Count; i++)
        {
            if (_deleted) return;

            var compilation = await tasks[i];

            projectCurrent++;
            var projectPercentTemp = (int)((projectCurrent / (double)projectTotal) * 100);
            if (projectPercentTemp != ProjectPercent)
            {
                ProjectPercent = projectPercentTemp;
                UpdateProgress();
            }

            if (compilation == null) continue;
            _compilations[projectsToCompile[i]] = compilation;
        }

        ProjectPercent = 100;

        Enabled = true;
        СлепокCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }

    public Compilation GetCompilation(Project project)
    {
        Debug.Assert(project != null);
        Debug.Assert(_compilations != null);
        return _compilations[project];
    }
}