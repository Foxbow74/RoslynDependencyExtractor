using Microsoft.CodeAnalysis;
using Microsoft.Win32;
using SolutionHelper.Infrastructure;
using SolutionHelper.Units;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

namespace SolutionHelper.Tabs;

public class SummaryTabViewModel : AbstractTabViewModel, IHasTick
{
    readonly ConcurrentDictionary<IAnalyzerEx, string> _analyzerStatuses = new();

    private bool _ran;
    private bool _done;

    private readonly SummaryAnalyzerOrderedList _unit = new();
    private readonly Dictionary<IAnalyzerEx, int> _order;
    private readonly DelegateCommand _clearCommand;

    public AnalyzerBundle AnalyzerBundle { get; }

    public SummaryTabViewModel(IEnumerable<WorkspaceViewModel> workspaceViewModels)
    {
        _order = _unit.Analyzers.Select((ex, i) => (ex, i)).ToDictionary(p => p.ex, p => p.i);
        AnalyzerBundle = new AnalyzerBundle(workspaceViewModels.Select(AnalyzerState.GetData));
        AnalyzerBundle.PropertyChanged += OnBundlePropertyChanged;
        RunCommand = new DelegateCommand(_ => Run(), _ => _ran == false);
        ExportToWikiCommand = new DelegateCommand(_ => ExecuteExportToWiki(), _ => _done == true);
        ExportToMdCommand = new DelegateCommand(_ => ExecuteExportToMd(), _ => _done == true);
        _clearCommand = new DelegateCommand(_ => Clear(), _ => _ran == false);

    }

    public SummaryTabViewModel This => this;

    public DelegateCommand RunCommand { get; }

    public DelegateCommand ExportToWikiCommand { get; }

    private void ExecuteExportToWiki()
    {
        // Save to file with dialog
        var dialog = new SaveFileDialog
        {
            Title = "Save Wiki Text",
            Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
            FileName = AnalyzerBundle.CurrentData.WorkspaceViewModel.FileNameWithoutExtension + ".txt",
            DefaultExt = ".txt"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var s = ExportToWiki().ToString();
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


    private void ExecuteExportToMd()
    {
        // Save to file with dialog
        var dialog = new SaveFileDialog
        {
            Title = "Save markdown Text",
            Filter = "Markdown Files (*.md)|*.md|All Files (*.*)|*.*",
            FileName = AnalyzerBundle.CurrentData.WorkspaceViewModel.FileNameWithoutExtension + ".md",
            DefaultExt = ".md"
        };

        if (dialog.ShowDialog() == true)
        {
            var s = ExportToMd().ToString();
            File.WriteAllText(dialog.FileName, s, Encoding.UTF8);
        }
    }

    public DelegateCommand ExportToMdCommand { get; }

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
                    System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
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
                    _done = true;
                    Dispatcher.BeginInvoke(() =>
                    {
                        var empties = HeaderedDatas.Where(e => e.IsEmpty).ToList();
                        foreach (var data in empties)
                        {
                            HeaderedDatas.Remove(data);
                        }

                        ExportToWikiCommand.Execute(null);
                    });
                }
            });
        }
    }

    private StringBuilder ExportToMd()
    {
        var sb = new StringBuilder();

        void Print(IEnumerable<INamedTypeSymbol> symbols)
        {
            var lsymbols = symbols.OrderBy(e => e.ToDisplayString()).ToList();
            if (lsymbols.Count > 0)
            {
                sb.AppendLine("```csharp");
                foreach (var symbol in lsymbols)
                {
                    sb.AppendLine($"{symbol.TypeKind.ToString().ToLower()} {symbol.ToDisplayString()}");
                }
                sb.AppendLine("```");
            }
        }

        void PrintMembers(IEnumerable<ISymbol> symbols)
        {
            var grps = symbols.GroupBy(s => s.ContainingType).OrderBy(e => e.Key.ToDisplayString()).ToList();
            if (grps.Count == 0) return;

            var sbOther = new StringBuilder();
            foreach (var grouping in grps)
            {
                var lst = grouping.OrderBy(e => e.ToDisplayString()).ToList();
                if (lst.Count > 1)
                {
                    var type = grouping.Key;
                    sb.AppendLine("```csharp");
                    sb.AppendLine($"{type.TypeKind.ToString().ToLower()} {type.ToDisplayString()}");
                    sb.AppendLine("{");
                    foreach (var symbol in lst.OfType<IFieldSymbol>())
                    {
                        sb.AppendLine($"  {symbol.Type.ToStr()} {symbol.Name};");
                    }
                    foreach (var symbol in lst.OfType<IPropertySymbol>())
                    {
                        var get = symbol.GetMethod == null ? "" : "get;";
                        var set = symbol.SetMethod == null ? "" : "set;";
                        sb.AppendLine($"  {symbol.Type.ToStr()} {symbol.Name} {{ {get}{set} }}");
                    }
                    foreach (var symbol in lst.OfType<IMethodSymbol>())
                    {
                        sb.AppendLine($"  {symbol.ToStr()};");
                    }
                    sb.AppendLine("}");
                    sb.AppendLine("```");
                }
                else
                {
                    foreach (var symbol in lst.OfType<IFieldSymbol>())
                    {
                        sbOther.AppendLine($"  {symbol.Type.Name} {symbol.ToDisplayString()};");
                    }
                    foreach (var symbol in lst.OfType<IPropertySymbol>())
                    {
                        var get = symbol.GetMethod == null ? "" : "get;";
                        var set = symbol.SetMethod == null ? "" : "set;";
                        sbOther.AppendLine($"  {symbol.Type.Name} {symbol.ToDisplayString()} {{ {get} {set} }}");
                    }
                    foreach (var symbol in lst.OfType<IMethodSymbol>())
                    {
                        sbOther.AppendLine($"  {symbol.ReturnType.Name} {symbol.ToDisplayString()};");
                    }
                    sbOther.AppendLine(lst[0].ToDisplayString());
                }
            }

            if (sbOther.Length > 0)
            {
                sb.AppendLine("```csharp");
                sb.AppendLine(sbOther.ToString());
                sb.AppendLine("```");
            }
        }

        Dictionary<ISymbol, List<string>> UseOther = new();

        foreach (var projectData in AnalyzerBundle.CurrentData.AnalyzedProjects.OrderBy(p => p.AssemblyName))
        {
            sb.AppendLine($"# {projectData.Name}");

            var unusedTypes = projectData.AllTypes.Except(projectData.Data.UsedTypes)
                .OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();
            var unusedMembers = projectData.AllMembers.Except(projectData.Data.UsedMembers)
                .OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();

            foreach (var unusedType in unusedTypes.Intersect(AnalyzerState.UsedTypes))
            {
                foreach (var data in AnalyzerBundle.OtherAnalyzerWorkspaceDatas)
                {
                    if (data.UsedTypes.Contains(unusedType))
                    {
                        if (UseOther.TryGetValue(unusedType, out var lst))
                        {
                            lst.Add(data.WorkspaceViewModel.FileNameWithoutExtension);
                        }
                        else
                        {
                            UseOther.Add(unusedType, [data.WorkspaceViewModel.FileNameWithoutExtension]);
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
                            lst.Add(data.WorkspaceViewModel.FileNameWithoutExtension);
                        }
                        else
                        {
                            UseOther.Add(symbol, [data.WorkspaceViewModel.FileNameWithoutExtension]);
                        }
                    }
                }
            }

            unusedMembers = unusedMembers.Except(AnalyzerState.UsedMembers).ToSymbolHashSet();
            unusedTypes = unusedTypes.Except(AnalyzerState.UsedTypes).ToSymbolHashSet();

            Print(unusedTypes);
            PrintMembers(unusedMembers);
        }

        foreach (var tuples in UseOther.SelectMany(p => p.Value.Select(s => (s, p))).GroupBy(p => p.s))
        {
            continue;
            sb.AppendLine($"# Used in {Path.GetFileName(tuples.Key)}");

            var symbols = tuples.Select(t => t.p.Key).ToList();

            Print(symbols.OfType<INamedTypeSymbol>());
            PrintMembers(symbols.Where(s => s is not INamedTypeSymbol));
        }

        return sb;
    }

    private StringBuilder ExportToWiki()
    {
        var sb = new StringBuilder();

        void Print(IEnumerable<INamedTypeSymbol> symbols)
        {
            var lsymbols = symbols.OrderBy(e => e.ToDisplayString()).ToList();
            if (lsymbols.Count > 0)
            {
                sb.AppendLine("<source>");
                foreach (var symbol in lsymbols)
                {
                    sb.AppendLine($"{symbol.TypeKind.ToString().ToLower()} {symbol.ToDisplayString()}");
                }
                sb.AppendLine("</source>");
            }
        }

        void PrintMembers(IEnumerable<ISymbol> symbols)
        {
            var grps = symbols.GroupBy(s => s.ContainingType).OrderBy(e => e.Key.ToDisplayString()).ToList();
            if (grps.Count == 0) return;

            var others = 0;
            
            var sbOther = new StringBuilder();
            foreach (var grouping in grps)
            {
                var lst = grouping.OrderBy(e => e.ToDisplayString()).ToList();
                if (lst.Count > 1)
                {
                    var type = grouping.Key;
                    sb.AppendLine("<source>");
                    sb.AppendLine($"{type.TypeKind.ToString().ToLower()} {type.ToDisplayString()}");
                    sb.AppendLine("{");
                    foreach (var symbol in lst.OfType<IFieldSymbol>())
                    {
                        sb.AppendLine($"  {symbol.Type.ToStr()} {symbol.Name};");
                    }
                    foreach (var symbol in lst.OfType<IPropertySymbol>())
                    {
                        var get = symbol.GetMethod == null ? "" : "get;";
                        var set = symbol.SetMethod == null ? "" : "set;";
                        sb.AppendLine($"  {symbol.Type.ToStr()} {symbol.Name} {{ {get}{set} }}");
                    }
                    foreach (var symbol in lst.OfType<IMethodSymbol>())
                    {
                        sb.AppendLine($"  {symbol.ToStr()};");
                    }
                    sb.AppendLine("""
                                  }
                                  </source>
                                  """);
                }
                else
                {
                    others++;
                    foreach (var symbol in lst.OfType<IFieldSymbol>())
                    {
                        sbOther.AppendLine($"  {symbol.Type.Name} {symbol.ToDisplayString()};");
                    }
                    foreach (var symbol in lst.OfType<IPropertySymbol>())
                    {
                        var get = symbol.GetMethod == null ? "" : "get;";
                        var set = symbol.SetMethod == null ? "" : "set;";
                        sbOther.AppendLine($"  {symbol.Type.Name} {symbol.ToDisplayString()} {{ {get} {set} }}");
                    }
                    foreach (var symbol in lst.OfType<IMethodSymbol>())
                    {
                        sbOther.AppendLine($"  {symbol.ReturnType.Name} {symbol.ToDisplayString()};");
                    }
                    sbOther.AppendLine(lst[0].ToDisplayString());
                }
            }

            if (sbOther.Length > 0)
            {
                sb.AppendLine("<source>");
                sb.AppendLine(sbOther.ToString());
                sb.AppendLine("</source>");
            }
        }

        Dictionary<ISymbol, List<string>> UseOther = new();

        foreach (var projectData in AnalyzerBundle.CurrentData.AnalyzedProjects.OrderBy(p => p.AssemblyName))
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
                            lst.Add(data.WorkspaceViewModel.FileNameWithoutExtension);
                        }
                        else
                        {
                            UseOther.Add(unusedType, [data.WorkspaceViewModel.FileNameWithoutExtension]);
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
                            lst.Add(data.WorkspaceViewModel.FileNameWithoutExtension);
                        }
                        else
                        {
                            UseOther.Add(symbol, [data.WorkspaceViewModel.FileNameWithoutExtension]);
                        }
                    }
                }
            }

            unusedMembers = unusedMembers.Except(AnalyzerState.UsedMembers).ToSymbolHashSet();
            unusedTypes = unusedTypes.Except(AnalyzerState.UsedTypes).ToSymbolHashSet();

            foreach (var symbol in unusedTypes)
            {
                if (symbol.Name.Contains("CheckОсновнаяПричинаОтказаInterceptor"))
                {
                    if (AnalyzerState.UsedMembers.Contains(symbol))
                    {

                    }
                    else
                    {

                    }
                }
            }
            
            Print(unusedTypes);
            PrintMembers(unusedMembers);
        }

        foreach (var tuples in UseOther.SelectMany(p=>p.Value.Select(s=>(s,p))).GroupBy(p=>p.s))
        {
            continue;
            sb.AppendLine($"=Used in {Path.GetFileName(tuples.Key)}=");

            var symbols = tuples.Select(t => t.p.Key).ToList();

            Print(symbols.OfType<INamedTypeSymbol>());
            PrintMembers(symbols.Where(s => s is not INamedTypeSymbol));
        }

        return sb;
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