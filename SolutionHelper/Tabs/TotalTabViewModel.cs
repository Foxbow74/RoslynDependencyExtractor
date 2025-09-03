using Microsoft.CodeAnalysis;
using SolutionHelper.Analyzers;
using SolutionHelper.Infrastructure;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace SolutionHelper.Tabs;

public class TotalTabViewModel : AbstractTabViewModel
{
    readonly Dictionary<IAnalyzer, string> _analyzerStatuses = new();
    private bool _ran;

    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private static readonly IAnalyzer[] _analyzers;

    static TotalTabViewModel()
    {
        _analyzers =
        [
            new TypeCollector(false),
            new TypeCollector(true),
            new CollectAssignableFrom(false),
            new CollectAssignableFrom(true),
            new CheckAssignableFrom(false),
            new CheckAssignableFrom(true),
            new CollectTypesUsedInXaml(false),
            new CollectTypesUsedInXaml(true),
            new CheckTypeExceptionsUsage(false),
            new CheckTypeExceptionsUsage(true),
            new CheckTypeUsage(false),
            new CheckTypeUsage(true),
            new MemberCollector(false),
            new MemberCollector(true),
            new CheckAttributedMembers(false),
            new CheckAttributedMembers(true),
            new CollectMembersUsedInXaml(false),
            new CollectMembersUsedInXaml(true),
            new CheckMembersUsage(false),
            new CheckMembersUsage(true),
            new FinalReport()
        ];


    }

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
                var hd = new HeaderedData(projectData, Data.OtherAnalyzerWorkspaceDatas);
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
            var lsymbols = symbols.OrderBy(e => e.ToDisplayString()).ToList();
            if (lsymbols.Count > 0)
            {
                sb.AppendLine($"==={header} ({lsymbols.Count})===");
                foreach (var symbol in lsymbols)
                {
                    sb.AppendLine(":" + symbol.ToDisplayString() + "<br>");
                }
            }
        }

        Dictionary<ISymbol, List<Solution>> UseOther = new();

        foreach (var projectData in HeaderedDatas.Select(h => h.ProjectData).OrderBy(p => p.AssemblyName))
        {
            sb.AppendLine($"={projectData.Name}=");

            var unusedTypes = projectData.AllTypes.Except(projectData.Data.UsedTypes).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();
            var unusedMembers = projectData.AllMembers.Except(projectData.Data.UsedMembers).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();

            foreach (var unusedType in unusedTypes.Intersect(GlobalInfo.UsedTypes))
            {
                foreach (var data in Data.OtherAnalyzerWorkspaceDatas)
                {
                    if (data.UsedTypes.Contains(unusedType))
                    {
                        if (UseOther.TryGetValue(unusedType, out var lst))
                        {
                            lst.Add(data.Solution);
                        }
                        else
                        {
                            UseOther.Add(unusedType, [data.Solution]);
                        }
                    }
                }
            }

            foreach (var symbol in unusedMembers.Intersect(GlobalInfo.UsedMembers))
            {
                foreach (var data in Data.OtherAnalyzerWorkspaceDatas)
                {
                    if (data.UsedMembers.Contains(symbol))
                    {
                        if (UseOther.TryGetValue(symbol, out var lst))
                        {
                            lst.Add(data.Solution);
                        }
                        else
                        {
                            UseOther.Add(symbol, [data.Solution]);
                        }
                    }
                }
            }

            unusedMembers = unusedMembers.Except(GlobalInfo.UsedMembers).ToSymbolHashSet();
            unusedTypes = unusedTypes.Except(GlobalInfo.UsedTypes).ToSymbolHashSet();
            
            Print(unusedTypes, "Types");
            Print(unusedMembers.Where(e => e.Kind == SymbolKind.Field), "Fields");
            Print(unusedMembers.Where(e => e.Kind == SymbolKind.Property), "Properties");
            Print(unusedMembers.Where(e => e.Kind == SymbolKind.Method), "Methods");
        }

        foreach (var tuples in UseOther.SelectMany(p=>p.Value.Select(s=>(s,p))).GroupBy(p=>p.s))
        {
            sb.AppendLine($"=Used in {Path.GetFileName(tuples.Key.FilePath)}=");

            var symbols = tuples.Select(t => t.p.Key).ToList();
            Print(symbols.OfType<INamedTypeSymbol>(), "Types");

            var members = symbols.Where(s=>s is not INamedTypeSymbol).GroupBy(s => s.ContainingType).OrderBy(s=>s.Key.ToDisplayString()).ToList();

            foreach (var pair in members)
            {
                sb.AppendLine($"=={pair.Key.ToDisplayString()}==");
                Print(pair.Where(e => e.Kind == SymbolKind.Field), "Fields");
                Print(pair.Where(e => e.Kind == SymbolKind.Property), "Properties");
                Print(pair.Where(e => e.Kind == SymbolKind.Method), "Methods");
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
                var s = sb.ToString();
                if (s.Length > 1024 * 2048)
                {
                    var add = "=That's not all, Folks=";
                    s = s.Substring(0, 1024 * 2048 - add.Length) + add.Length;
                }
                File.WriteAllText(dialog.FileName, s, Encoding.UTF8);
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

        foreach (var analyzer in _analyzers)
        {
            if (_cancellationTokenSource.Token.IsCancellationRequested) return;
            await Data.ProcessAnalyzer(analyzer, progress, _cancellationTokenSource.Token);
        }
    }

    private void Report((IAnalyzer, string) pair)
    {
        _analyzerStatuses[pair.Item1] = pair.Item2;
        var lst = _analyzerStatuses.Select(p => p.Key.GetType().Name + ": " + p.Value).ToList();
        Report(string.Join(Environment.NewLine, lst));
    }

    public override void OnClose()
    {
        base.OnClose();
        _cancellationTokenSource.Cancel();
    }
}