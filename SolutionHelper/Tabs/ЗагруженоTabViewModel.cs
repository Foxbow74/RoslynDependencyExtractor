using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.Win32;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public class ЗагруженоTabViewModel : AbstractTabViewModel
{
    private const string SlnHistoryFile = "sln_history.txt";
    private List<string> _slnHistory = new();

    public ЗагруженоTabViewModel(MainWindow mainWindow)
    {
        MainWindow = mainWindow;

        СтилиCommand = new RelayCommand(_ => ExecuteСтилиCommand(), _ => SelectedWorkspace!=null);
        TotalCommand = new RelayCommand(_ => ExecuteTotalCommand(), _ => SelectedWorkspace != null);

        LoadSlnHistory();
    }

    public override string Title => "Загружено";

    public MainWindow MainWindow { get; }

    public ObservableCollection<WorkspaceViewModel> Workspaces { get; } = [];

    private void ExecuteTotalCommand()
    {
        var lst = Workspaces.Where(e => e.IsMarked).ToList();
        MainWindow.Tabs.Add(new TotalTabViewModel(SelectedWorkspace, lst));
    }

    public RelayCommand СтилиCommand { get; }

    public RelayCommand TotalCommand { get; }

    public RelayCommand ВыбратьCommand => new(_ => Выбрать(), _ => !string.IsNullOrEmpty(SlnPath));

    public RelayCommand ЗагрузитьCommand => new(_ => Загрузить(), _ => !string.IsNullOrEmpty(SlnPath));

    public string SlnPath { get; set; }

    public void Remove(WorkspaceViewModel workspaceViewModel)
    {
        Workspaces.Remove(workspaceViewModel);
    }

    private void ExecuteСтилиCommand()
    {
        var lst = Workspaces.Where(e => e.IsMarked).ToList();
        MainWindow.Tabs.Add(new СтилиTabViewModel(SelectedWorkspace, lst));
    }

    private void LoadSlnHistory()
    {
        if (File.Exists(SlnHistoryFile))
        {
            _slnHistory = File.ReadAllLines(SlnHistoryFile).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            foreach (var path in _slnHistory)
            {
                SlnPathes.Add(path);
            }
            SlnPath = SlnPathes.FirstOrDefault();
        }
    }

    public List<string> SlnPathes { get; } = [];
    
    public WorkspaceViewModel SelectedWorkspace { get; set; }

    private void SaveSlnHistory()
    {
        File.WriteAllLines(SlnHistoryFile, _slnHistory);
    }

    private void Выбрать()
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
            if (!_slnHistory.Contains(selectedPath))
            {
                _slnHistory.Add(selectedPath);
                SlnPathes.Add(selectedPath);
                SaveSlnHistory();
            }
            OnPropertyChanged(nameof(SlnPathes));

            SlnPath = selectedPath;
            OnPropertyChanged(nameof(SlnPath));
        }
    }

    private void Загрузить()
    {
        var fileName = SlnPath;
        if (Workspaces.Any(w => w.FileName == fileName)) return;

        using var workspace = MSBuildWorkspace.Create();

        if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
        {
            MessageBox.Show("Пожалуйста, выберите корректный файл решения.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        Workspaces.Add(new WorkspaceViewModel(this, workspace, fileName, MainWindow));
    }
}