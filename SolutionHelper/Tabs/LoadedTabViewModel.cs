using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.Win32;
using SolutionHelper.Infrastructure;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;

namespace SolutionHelper.Tabs;

public class LoadedTabViewModel : AbstractTabViewModel
{
    private const string WorkspacesFile = "sln_history.txt";

    public WorkspaceViewModel SelectedWorkspace { get; set; }

    public LoadedTabViewModel(MainWindow mainWindow)
    {
        MainWindow = mainWindow;

        StylesCommand = new DelegateCommand(_ => OpenStylesTab(), _ => SelectedWorkspace!=null);
        SummaryCommand = new DelegateCommand(_ => OpenSummaryTab(), _ => Workspaces.Any(e => e.IsMarked));

        LoadSlnHistory();
    }

    public override string Title => "Loaded";

    public MainWindow MainWindow { get; }

    public ObservableCollection<WorkspaceViewModel> Workspaces { get; } = [];

    private void OpenSummaryTab()
    {
        MainWindow.Tabs.Add(new SummaryTabViewModel(Workspaces.Where(e => e.IsMarked)));
    }

    public DelegateCommand StylesCommand { get; }

    public DelegateCommand SummaryCommand { get; }

    public DelegateCommand SelectSolutionCommand => new(_ => SelectSolution(), _ => true);

    public void Remove(WorkspaceViewModel workspaceViewModel)
    {
        Workspaces.Remove(workspaceViewModel);
        SaveWorkspaces();
    }

    private void OpenStylesTab()
    {
        var lst = Workspaces.Where(e => e.IsMarked).ToList();
        MainWindow.Tabs.Add(new StylesTabViewModel(SelectedWorkspace, lst));
    }

    private void LoadSlnHistory()
    {
        if (File.Exists(WorkspacesFile))
        {
            foreach (var fileName in File.ReadAllLines(WorkspacesFile).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(s => s))
            {
                if (File.Exists(fileName))
                {
                    AddWorkspace(fileName);
                }
            }
        }
    }

    private void SaveWorkspaces()
    {
        File.WriteAllLines(WorkspacesFile, Workspaces.Select(e=>e.FileName));
    }

    private void SelectSolution()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Solution Files (*.sln)|*.sln",
            Title = "Выберите файл решения",
            CheckFileExists = true,
            CheckPathExists = true
        };

        if (dialog.ShowDialog() == true)
        {
            var selectedPath = dialog.FileName;
            AddWorkspace(selectedPath);
            SaveWorkspaces();
        }
    }

    private WorkspaceViewModel? AddWorkspace(string fileName)
    {
        using var workspace = MSBuildWorkspace.Create();

        if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
        {
            MessageBox.Show("Пожалуйста, выберите корректный файл решения.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            return null;
        }

        var workspaceViewModel = new WorkspaceViewModel(this, workspace, fileName, MainWindow);
        Workspaces.Add(workspaceViewModel);
        return workspaceViewModel;
    }
}