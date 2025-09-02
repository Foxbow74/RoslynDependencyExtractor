using System.ComponentModel;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public abstract class AbstractWorkTabViewModel : AbstractTabViewModel
{
    public WorkspaceViewModel WorkspaceViewModel { get; }

    public List<WorkspaceViewModel> WorkspaceViewModels { get; set; }

    public AsyncRelayCommand Command { get; }

    protected abstract Task ExecuteAsync(IProgress<string> progress);

    protected virtual bool CanExecuteCommand()
    {
        return WorkspaceViewModel.Enabled && WorkspaceViewModels.All(e => e.Enabled);
    }

    protected AbstractWorkTabViewModel(WorkspaceViewModel workspaceViewModel) : this(workspaceViewModel, [])
    {
    }

    protected AbstractWorkTabViewModel(WorkspaceViewModel workspaceViewModel,
        List<WorkspaceViewModel> workspaceViewModels)
    {
        WorkspaceViewModel = workspaceViewModel;
        WorkspaceViewModels = workspaceViewModels.Where(e => e != WorkspaceViewModel).ToList();
        Command = new AsyncRelayCommand(_ => ExecuteAsync(new Progress<string>(Report)),
            _ => CanExecuteCommand());

        WorkspaceViewModel.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
        foreach (var wvm in WorkspaceViewModels)
        {
            wvm.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
        }

        OnReady();
    }

    private void OnWorkspaceViewModelOnPropertyChanged(object? _, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkspaceViewModel.Enabled))
        {
            Command.RaiseCanExecuteChanged();
        }

        if (e.PropertyName == nameof(WorkspaceViewModel.IsReady))
        {
            if (WorkspaceViewModel.IsReady && WorkspaceViewModels.All(e => e.IsReady))
            {
                OnReady();
            }
        }
    }

    protected void OnReady()
    {
        if (Command.CanExecute(null))
        {
            Command.Execute(null);
        }
    }

    protected override void Dispose(bool disposing)
    {
        WorkspaceViewModel.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
        foreach (var wvm in WorkspaceViewModels)
        {
            wvm.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
        }
    }

    protected static bool IsGeneratedPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        path = path.Replace('/', '\\');
        return path.Contains(@"\obj\") || path.Contains(@"\bin\")
                                       || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                                       || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase)
                                       || path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)
                                       || path.EndsWith("AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase);
    }
}