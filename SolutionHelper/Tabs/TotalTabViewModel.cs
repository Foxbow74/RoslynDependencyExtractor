using Microsoft.CodeAnalysis;
using SolutionHelper.Analyzers;
using SolutionHelper.Infrastructure;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace SolutionHelper.Tabs;

public class TotalTabViewModel : AbstractTabViewModel
{
    readonly Dictionary<IAnalyzer, string> _analyzerStatuses = new();
    private bool _ran;

    private readonly CancellationTokenSource _cancellationTokenSource = new();

    public AnalyzerData Data { get; }

    public TotalTabViewModel(WorkspaceViewModel workspaceViewModel, List<WorkspaceViewModel> workspaceViewModels)
    {
        Data = new AnalyzerData(GlobalInfo.GetData(workspaceViewModel), workspaceViewModels.Where(e=>e!=workspaceViewModel).Select(GlobalInfo.GetData));
        Data.PropertyChanged += OnDataPropertyChanged;
        Run();
    }

    private void OnDataPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(Run);
    }

    public ObservableCollection<HeaderedData> HeaderedDatas { get; } = [];

    private void Run()
    {
        if (Data.IsReady && !_ran)
        {
            _ran = true;

            Data.Prepare();

            HeaderedDatas.Clear();

            foreach (var projectData in Data.CurentData.AnalyzedProjects.OrderBy(e=>e.FilePath))
            {
                var hd = new HeaderedData(projectData);
                HeaderedDatas.Add(hd);
            }

            Task.Run(ExecuteAsync).ContinueWith(task =>
            {
                if (task.Exception != null)
                {
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        System.Windows.MessageBox.Show(
                            task.Exception?.GetBaseException().Message ?? "Unknown error",
                            "Error",
                            System.Windows.MessageBoxButton.OK,
                            System.Windows.MessageBoxImage.Error
                        );
                    });
                }
                else
                {
                    Dispatcher.Invoke(() =>
                    {
                        var empties = HeaderedDatas.Where(e => e.IsEmpty).ToList();
                        foreach (var data in empties)
                        {
                            HeaderedDatas.Remove(data);
                        }

                        ImportToWiki();
                    });
                }
            });
        }
    }

    // ...

    private void ImportToWiki()
    {
        var sb = new StringBuilder();

        void Print(IEnumerable<ISymbol> symbols, string header)
        {
            var lsymbols = symbols.ToList();
            if (lsymbols.Count > 0)
            {
                sb.AppendLine($"==={header} ({lsymbols.Count})===");
                foreach (var symbol in lsymbols)
                {
                    sb.AppendLine(":" + symbol.ToDisplayString() + "<br>");
                }
            }
        }

        foreach (var projectData in HeaderedDatas.Where(e => !e.IsEmpty).Select(h => h.ProjectData).OrderBy(p => p.AssemblyName))
        {
            sb.AppendLine($"={projectData.Name}=");

            var unusedTypes = projectData.AllTypes.Where(e => !GlobalInfo.UsedTypes.Contains(e)).OrderBy(e => e.ToDisplayString()).ToList();

            Print(unusedTypes, "Types");

            var unusedMembers = projectData.AllMembers.Where(e => !GlobalInfo.UsedMembers.Contains(e)).OrderBy(e => e.ToDisplayString()).ToList();

            Print(unusedMembers.Where(e => e.Kind == SymbolKind.Field), "Fields");
            Print(unusedMembers.Where(e => e.Kind == SymbolKind.Property), "Properties");
            Print(unusedMembers.Where(e => e.Kind == SymbolKind.Method), "Methods");

            if (projectData.UseOther.Count > 0)
            {
                sb.AppendLine($"==Other solutions ({projectData.UseOther.Count})==");
                foreach (var pair1 in projectData.UseOther.GroupBy(pair => string.Join(", ", pair.Value.Select(e => Path.GetFileNameWithoutExtension(e.FilePath)).OrderBy(s => s).ToArray())))
                {
                    var add = pair1.Select(e => e.Key).OrderBy(s => s.ToDisplayString());

                    Print(add, pair1.Key);
                }
            }
        }

        // Save to file with dialog
        var dialog = new SaveFileDialog
        {
            Title = "Save Wiki Text",
            Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            FileName = Path.GetFileNameWithoutExtension(Data.CurentData.Solution.FilePath) + ".txt",
            DefaultExt = ".txt"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                File.WriteAllText(dialog.FileName, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    "Failed to save file: " + ex.Message,
                    "Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error
                );
            }
        }
    }

    public override string Title => "Total";

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Data.PropertyChanged -= OnDataPropertyChanged;
        Data.Dispose();
    }

    private async Task ExecuteAsync()
    {
        var progress = (IProgress<(IAnalyzer, string)>)new Progress<(IAnalyzer, string)>(Report);

        var analyzers = new IAnalyzer[]
        {
            new TypeCollector(),
            new CollectAssignableFrom(),
            new CheckAssignableFrom(),
            new CollectTypesUsedInXaml(),
            new CheckTypeExceptionsUsage(),
            new CheckTypeUsage(false),
            new CheckTypeUsage(true),
            new MemberCollector(),
            new CheckAttributedMembers(),
            new CollectMembersUsedInXaml(),
            new CheckMembersUsage(false),
            new CheckMembersUsage(true),
            new FinalReport()
        };

        foreach (var analyzer in analyzers)
        {
            if (_cancellationTokenSource.Token.IsCancellationRequested) return;
            await Data.ProcessAnalyzer(analyzer, progress, _cancellationTokenSource.Token);
        }
    }

    private void Report((IAnalyzer, string) pair)
    {
        _analyzerStatuses[pair.Item1] = pair.Item2;
        Report(string.Join(Environment.NewLine, _analyzerStatuses.Select(p=>p.Key.GetType().Name + ": " + p.Value)));
    }

    public override void OnClose()
    {
        base.OnClose();
        _cancellationTokenSource.Cancel();
    }
}