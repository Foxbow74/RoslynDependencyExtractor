using Microsoft.CodeAnalysis;
using Microsoft.Win32;
using SolutionHelper.Infrastructure;
using SolutionHelper.Units;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace SolutionHelper.Tabs;

public class SummaryTabViewModel : AbstractTabViewModel
{
    private bool _ran;
    private bool _done;

    private readonly SummaryAnalyzerOrderedList _unit = new();
    
    public AnalyzerBundle AnalyzerBundle { get; }

    public override string Title { get; }

    public SummaryTabViewModel(IList<WorkspaceViewModel> workspaceViewModels, WorkspaceViewModel target)
    {
        Title = "Unused " + target.FileNameWithoutExtension;
        List<AnalyzerWorkspaceData> list = new();

        if (!workspaceViewModels.Contains(target))
        {
            workspaceViewModels.Add(target);
        }

        foreach (var workspaceViewModel in workspaceViewModels)
        {
            var data = AnalyzerState.GetData(workspaceViewModel);
            data.IsTarget = workspaceViewModel == target;
            list.Add(data);
            
        }
        AnalyzerBundle = new AnalyzerBundle(list);
        AnalyzerBundle.PropertyChanged += OnBundlePropertyChanged;

        RunCommand = new AsyncCommand(_ => ExecuteRun(), _ => _ran == false);
        ExportToWikiCommand = new AsyncCommand(_ => ExecuteExportToWiki(), _ => _done);
        ExportToMdCommand = new AsyncCommand(_ => ExecuteExportToMd(), _ => _done);
        ClearCommand = new DelegateCommand(_ => Clear(), _ => _ran == false);

        foreach (var model in workspaceViewModels)
        {
            if (!model.Enabled)
            { 
                model.LoadCommand.Execute(null);
            }
        }
    }

    public SummaryTabViewModel This => this;

    public AsyncCommand ExportToMdCommand { get; }

    public string SaveTo { get; set; }

    public DelegateCommand ClearCommand { get; }

    public AsyncCommand RunCommand { get; }

    public AsyncCommand ExportToWikiCommand { get; }

    private async Task ExecuteExportToWiki()
    {
        try
        {
            var s = ExportToWiki().ToString();

            var fileName = Path.Combine(SaveTo, AnalyzerBundle.CurrentData.WorkspaceViewModel.FileNameWithoutExtension + ".txt");
            await File.WriteAllTextAsync(fileName, s, Encoding.UTF8);
            Trace.WriteLine("Exported to " + fileName);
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

    private async Task ExecuteExportToMd()
    {
        var s = ExportToMd().ToString();

        var fileName = Path.Combine(SaveTo, AnalyzerBundle.CurrentData.WorkspaceViewModel.FileNameWithoutExtension + ".md");
        
        await File.WriteAllTextAsync(fileName, s, Encoding.UTF8);

        Trace.WriteLine("Exported to " + fileName);
    }

    private void OnBundlePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(ExecuteRun);
    }

    //public ObservableCollection<HeaderedData> HeaderedDatas { get; } = [];

    public ObservableCollection<AbstractHierarchyItem> Tree { get; } = [];

    private void Clear()
    {
        foreach (var projectData in AnalyzerBundle.CurrentData.AnalyzedProjects.OrderBy(e => e.FilePath))
        {
            projectData.ClearAnalyzersDone();
        }

        Report("");
    }

    private async Task ExecuteRun()
    {
        if (AnalyzerBundle.IsReady && !_ran)
        {
            _ran = true;

            if (string.IsNullOrEmpty(SaveTo))
            {

                var dialog = new SaveFileDialog
                {
                    Title = "Save Wiki Text",
                    Filter = "Text Files (*.txt)|*.txt|All Files (*.*)|*.*",
                    FileName = AnalyzerBundle.CurrentData.WorkspaceViewModel.FileNameWithoutExtension + ".txt",
                    DefaultExt = ".txt"
                };

                if (dialog.ShowDialog() != true)
                {
                    return;
                }

                SaveTo = Path.GetDirectoryName(dialog.FileName)!;
            }

            AnalyzerBundle.Prepare();

            //HeaderedDatas.Clear();

            //foreach (AnalyzerProjectData projectData in AnalyzerBundle.CurrentData.AnalyzedProjects.OrderBy(e=>e.FilePath))
            //{
            //    var hd = new HeaderedData(projectData);
            //    HeaderedDatas.Add(hd);
            //}

            var gg = AnalyzerBundle.CurrentData.AnalyzedProjects.GroupBy(e => Path.GetDirectoryName(e.FilePath)).ToDictionary(e => e.Key, e => e.ToList());

            //var skip = AnalyzerBundle.CurrentData.WorkspaceViewModel.Directory;

            HashSet<string> dirs = new();
            foreach (var ggKey in gg.Keys)
            {
                var path = ggKey;

                while (path!=null && path !="\\" && !dirs.Contains(path))
                {
                    dirs.Add(path);
                    path = Path.GetDirectoryName(path);
                }
            }

            Dictionary<string, AbstractHierarchyItem> nodes = new();

            foreach (var dir in dirs.OrderBy(e=>e))
            {
                if (!nodes.TryGetValue(dir, out var node))
                {
                    node = new DirectoryHierarchyItem
                    {
                        //Name = dir.Key,
                        FullPath = dir
                    };
                    var parentPath = Path.GetDirectoryName(dir);
                    if (parentPath != null && nodes.TryGetValue(parentPath, out var parentNode))
                    {
                        node.Parent = parentNode;
                    }
                    nodes.Add(dir, node);
                    
                }
                else
                {
                    throw new NotImplementedException("что-то странное");
                }
            }


            foreach (var pair in nodes.Where(e => e.Value.Parent == null).ToList())
            {
                if (nodes.TryGetValue(Path.GetDirectoryName(pair.Key)??"", out var parent))
                {
                    pair.Value.Parent = parent;
                }
            }


            //заменить папки на проекты
            foreach (var projectData in AnalyzerBundle.CurrentData.AnalyzedProjects)
            {
                if (nodes.TryGetValue(Path.GetDirectoryName(projectData.FilePath), out var node))
                {
                    nodes[node.FullPath] = projectData.ProjectDataHierarchyItem = new ProjectDataHierarchyItem(node.Parent, projectData);
                    
                    node.Parent = null;
                }
                else
                {
                    throw new NotImplementedException("что-то странное");
                }
            }

            bool changed;
            do
            {
                changed = false;
                var lst = nodes.Where(e => e.Value.Children.Count == 1).ToList();
                foreach (var pair in lst)
                {
                    var oneChildParent = pair.Value;

                    if (oneChildParent is ProjectDataHierarchyItem)
                    {
                        throw new InvalidOperationException("1");
                    }
                    
                    var oneChild = oneChildParent.Children[0];
                    oneChild.Parent = oneChildParent.Parent;
                    oneChildParent.Parent = null;
                    nodes[oneChildParent.FullPath] = oneChild;
                    nodes.Remove(oneChild.FullPath);
                    changed = true;
                }
            } while (changed);

            do
            {
                changed = false;
                foreach (var pair in nodes.Where(e => e.Value.Parent != null).ToList())
                {
                    if (!pair.Value.Parent.Children.Contains(pair.Value))
                    {
                        throw new NotImplementedException("что-то странное");
                    }
                    nodes.Remove(pair.Key);
                    changed = true;
                }

                foreach (var pair in nodes.Where(e => e.Value is DirectoryHierarchyItem && e.Value.Children.Count == 0).ToList())
                {
                    if (pair.Value.Parent != null)
                    {
                        pair.Value.Parent = null;
                    }
                    nodes.Remove(pair.Key);
                    changed = true;
                }

                if (nodes.Count == 1)
                {
                    var first = nodes.First();
                    nodes.Remove(first.Key);
                    foreach (var child in first.Value.Children.ToList())
                    {
                        child.Parent = first.Value.Parent;
                        nodes[child.FullPath] = child;
                    }
                    changed = true;
                }
            } while (changed);

            Tree.Clear();
            foreach (var item in nodes.Values)
            {
                Tree.Add(item);
            }

            try
            {
                foreach (var analyzer in _unit.Analyzers)
                {
                    if (_unit.CancelationTokenSource.Token.IsCancellationRequested) return;
                    await AnalyzerBundle.RunAnalyzerAsync(analyzer, _unit.CancelationTokenSource.Token);
                }

                _done = true;

                foreach (var item in Tree)
                {
                    item.DeleteEmpty();
                }

                foreach (var item in Tree.Where(e=>e.IsEmpty).ToList())
                {
                    Tree.Remove(item);
                }

                await ExecuteExportToWiki();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    ex.GetBaseException().Message,
                    "Error",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error
                );
            }
            finally
            {
                _ran = false;
            }
        }
    }

    private static bool Склеить(Dictionary<string, AbstractHierarchyItem> nodes, AbstractHierarchyItem? parent)
    {
        bool result = false;
        var children = nodes.Values.Where(e => e.Parent == parent).ToList(); //куст
        if (children.Count == 1)
        {
            var toDel = parent;
            
            foreach (var child in children)
            {
                child.Parent = parent;
            }

            nodes.Remove(toDel.FullPath);
            result =true;
        }
            
        foreach (var child in children)
        {
            Склеить(nodes, child);
        }
        return result;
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

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        AnalyzerBundle.Dispose();
    }

    public override void OnClose()
    {
        base.OnClose();
        _unit.CancelationTokenSource.Cancel();
    }
}