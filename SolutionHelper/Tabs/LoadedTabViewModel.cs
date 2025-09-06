using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.Win32;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public class LoadedTabViewModel : AbstractTabViewModel
{
    private const string SlnHistoryFile = "sln_history.txt";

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

    public DelegateCommand LoadSolutionCommand => new(_ => LoadSolution(), _ => !string.IsNullOrEmpty(SlnPath));

    public string SlnPath { get; set; }

    public void Remove(WorkspaceViewModel workspaceViewModel)
    {
        Workspaces.Remove(workspaceViewModel);
    }

    private void OpenStylesTab()
    {
        var lst = Workspaces.Where(e => e.IsMarked).ToList();
        MainWindow.Tabs.Add(new StylesTabViewModel(SelectedWorkspace, lst));
    }

    private void LoadSlnHistory()
    {
        if (File.Exists(SlnHistoryFile))
        {
            SlnPaths.Clear();
            foreach (var s in File.ReadAllLines(SlnHistoryFile).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(s => s))
            {
                if (File.Exists(s))
                {
                    SlnPaths.Add(s);
                }
            }
            SlnPath = SlnPaths.FirstOrDefault();
        }
    }

    public ObservableCollection<string> SlnPaths { get; } = [];
    
    public WorkspaceViewModel SelectedWorkspace { get; set; }

    private void SaveSlnHistory()
    {
        File.WriteAllLines(SlnHistoryFile, SlnPaths);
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
            if (!SlnPaths.Contains(selectedPath))
            {
                SlnPaths.Add(selectedPath);
                SaveSlnHistory();
            }

            SlnPath = selectedPath;
            OnPropertyChanged(nameof(SlnPath));
        }
    }

    private async void LoadSolution()
    {
        var fileName = SlnPath;
        if (Workspaces.Any(w => w.FileName == fileName)) return;

        using var workspace = MSBuildWorkspace.Create();

        if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
        {
            MessageBox.Show("Пожалуйста, выберите корректный файл решения.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var workspaceViewModel = new WorkspaceViewModel(this, workspace, fileName, MainWindow);
        Workspaces.Add(workspaceViewModel);

        await workspaceViewModel.OpenSolutionAsync();
    }
}