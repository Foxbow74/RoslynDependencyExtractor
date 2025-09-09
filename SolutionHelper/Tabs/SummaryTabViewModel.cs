using Microsoft.CodeAnalysis;
using Microsoft.Win32;
using SolutionHelper.Infrastructure;
using SolutionHelper.Units;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;

namespace SolutionHelper.Tabs;

public class SummaryTabViewModel : AbstractTabViewModel, IHasTick
{
    readonly ConcurrentDictionary<IAnalyzerEx, string> _analyzerStatuses = new();
    
    private bool _ran;

    private readonly UnusedTypesAndMembers _unit = new();
    private readonly Dictionary<IAnalyzerEx, int> _order;
    private readonly DelegateCommand _clearCommand;

    public AnalyzerBundle AnalyzerBundle { get; }

    public SummaryTabViewModel(IEnumerable<WorkspaceViewModel> workspaceViewModels)
    {
        _order = _unit.Analyzers.Select((ex, i) => (ex, i)).ToDictionary(p => p.ex, p => p.i);
        AnalyzerBundle = new AnalyzerBundle(workspaceViewModels.Select(AnalyzerState.GetData));
        AnalyzerBundle.PropertyChanged += OnBundlePropertyChanged;
        RunCommand = new DelegateCommand(_ => Run(), _ => _ran == false);
        _clearCommand = new DelegateCommand(_ => Clear(), _ => _ran == false);

    }

    public SummaryTabViewModel This => this;

    public DelegateCommand RunCommand { get; }

    public DelegateCommand ClearCommand => _clearCommand;

    private void OnBundlePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(Run);
    }

    public ObservableCollection<HeaderedData> HeaderedDatas { get; } = [];

    private void Clear()
    {
        foreach (var projectData in AnalyzerBundle.CurrentData.AnalyzedProjects.OrderBy(e => e.FilePath))
        {
            projectData.ClearAnalyzersDone();
        }

        Report("");

    }

    private void Run()
    {
        if (AnalyzerBundle.IsReady && !_ran)
        {
            _ran = true;

            AnalyzerBundle.Prepare();

            HeaderedDatas.Clear();

            foreach (var projectData in AnalyzerBundle.CurrentData.AnalyzedProjects.OrderBy(e=>e.FilePath))
            {
                var hd = new HeaderedData(projectData);
                HeaderedDatas.Add(hd);
            }

            Task.Run(ExecuteAsync).ContinueWith(task =>
            {
                _ran = false;
                RunCommand.RaiseCanExecuteChanged();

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

        void Print(IEnumerable<INamedTypeSymbol> symbols, string header)
        {
            var lsymbols = symbols.OrderBy(e => e.ToDisplayString()).ToList();
            if (lsymbols.Count > 0)
            {
                sb.AppendLine($"==={header} ({lsymbols.Count})===");
                sb.AppendLine("<source lang=\"csharp\">");
                foreach (var symbol in lsymbols)
                {
                    sb.AppendLine(symbol.ToDisplayString());
                }
                sb.AppendLine("</source>");
            }
        }

        void PrintMembers(IEnumerable<ISymbol> symbols, string header)
        {
            var grps = symbols.GroupBy(s => s.ContainingType).OrderBy(e => e.Key.ToDisplayString()).ToList();
            if (grps.Count == 0) return;

            var others = 0;
            
            sb.AppendLine($"=={header} ({grps.Sum(e => e.Count())})==");

            var sbOther = new StringBuilder();
            foreach (var grouping in grps)
            {
                var lst = grouping.OrderBy(e => e.ToDisplayString()).ToList();
                if (lst.Count > 1)
                {
                    sb.AppendLine($"{grouping.Key.ToDisplayString()} ({lst.Count})");
                    sb.AppendLine("<source lang=\"csharp\">");
                    foreach (var symbol in lst)
                    {
                        sb.AppendLine("  " + symbol.Name);
                    }
                    sb.AppendLine("</source>");
                }
                else
                {
                    others++;
                    sbOther.AppendLine(lst[0].ToDisplayString());
                }
            }
            sb.AppendLine("<source lang=\"csharp\">");
            sb.AppendLine(sbOther.ToString());
            sb.AppendLine("</source>");
        }

        Dictionary<ISymbol, List<Solution>> UseOther = new();

        foreach (var projectData in HeaderedDatas.Select(h => h.ProjectData).OrderBy(p => p.AssemblyName))
        {
            sb.AppendLine($"={projectData.Name}=");

            var unusedTypes = projectData.AllTypes.Except(projectData.Data.UsedTypes).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();
            var unusedMembers = projectData.AllMembers.Except(projectData.Data.UsedMembers).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();

            foreach (var unusedType in unusedTypes.Intersect(AnalyzerState.UsedTypes))
            {
                foreach (var data in AnalyzerBundle.OtherAnalyzerWorkspaceDatas)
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

            foreach (var symbol in unusedMembers.Intersect(AnalyzerState.UsedMembers))
            {
                foreach (var data in AnalyzerBundle.OtherAnalyzerWorkspaceDatas)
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

            unusedMembers = unusedMembers.Except(AnalyzerState.UsedMembers).ToSymbolHashSet();
            unusedTypes = unusedTypes.Except(AnalyzerState.UsedTypes).ToSymbolHashSet();
            
            Print(unusedTypes, "Types");
            PrintMembers(unusedMembers.Where(e => e.Kind == SymbolKind.Field), "Fields");
            PrintMembers(unusedMembers.Where(e => e.Kind == SymbolKind.Property), "Properties");
            PrintMembers(unusedMembers.Where(e => e.Kind == SymbolKind.Method), "Methods");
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
                PrintMembers(pair.Where(e => e.Kind == SymbolKind.Field), "Fields");
                PrintMembers(pair.Where(e => e.Kind == SymbolKind.Property), "Properties");
                PrintMembers(pair.Where(e => e.Kind == SymbolKind.Method), "Methods");
            }
        }

        // Save to file with dialog
        var dialog = new SaveFileDialog
        {
            Title = "Save Wiki Text",
            Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            FileName = Path.GetFileNameWithoutExtension(AnalyzerBundle.CurrentData.WorkspaceViewModel.FileName) + ".txt",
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

    public override string Title => "Summary";

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        AnalyzerBundle.Dispose();
    }

    private async Task ExecuteAsync()
    {
        var progress = (IProgress<(IAnalyzerEx, string)>)new Progress<(IAnalyzerEx, string)>(EnqueueTick);

        foreach (var analyzer in _unit.Analyzers)
        {
            if (_unit.CancelationTokenSource.Token.IsCancellationRequested) return;
            await AnalyzerBundle.RunAnalyzerAsync(analyzer, progress, _unit.CancelationTokenSource.Token);
        }
    }

    private void EnqueueTick((IAnalyzerEx, string) pair)
    {
        _analyzerStatuses[pair.Item1] = pair.Item2;
        AnalyzerState.EnqueueTick(this);
    }

    public override void OnClose()
    {
        base.OnClose();
        _unit.CancelationTokenSource.Cancel();
    }

    public void Tick()
    {
        var lst = _analyzerStatuses.OrderByDescending(a=> _order[a.Key]).Select(p => p.Key.GetType().Name + ": " + p.Value).ToList();
        Report(string.Join(Environment.NewLine, lst));
    }
}