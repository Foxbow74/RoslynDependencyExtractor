using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;

using SolutionHelper.Tabs;

namespace SolutionHelper.Infrastructure;

public class AnalyzerWorkspaceData : NotifierBase
{
    private bool _isPrepared;
    
    private List<AnalyzerProjectData>? _analyzedProjects;

    public WorkspaceViewModel WorkspaceViewModel { get; }

    public ConcurrentSymbolHashSet<INamedTypeSymbol> UsedTypes { get; } = new();

    public ConcurrentSymbolHashSet<ISymbol> UsedMembers { get; } = new();

    public ConcurrentSymbolHashSet<ISymbol> AllMembers { get; set; } = new();

    public bool IsReady => WorkspaceViewModel.IsReady;

    public bool Enabled => WorkspaceViewModel.Enabled;

    public IReadOnlyList<AnalyzerProjectData> AnalyzedProjects => _analyzedProjects??throw new Exception("_analyzedProjects not initialized");

    public AnalyzerWorkspaceData(WorkspaceViewModel workspaceViewModel)
    {
        WorkspaceViewModel = workspaceViewModel;
        WorkspaceViewModel.PropertyChanged += OnWorkspaceViewModelOnPropertyChanged;
    }

    public Compilation GetCompilation(Project project)
    {
        return WorkspaceViewModel.GetCompilation(project);
    }

    private void OnWorkspaceViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is WorkspaceViewModel vm)
        {
            if (e.PropertyName == nameof(WorkspaceViewModel.Enabled))
            {
                OnPropertyChanged(nameof(Enabled));
            }

            if (e.PropertyName == nameof(WorkspaceViewModel.IsReady))
            {
                OnPropertyChanged(nameof(IsReady));
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        WorkspaceViewModel.PropertyChanged -= OnWorkspaceViewModelOnPropertyChanged;
    }

    public void Prepare()
    {
        if(_isPrepared) return;
        _isPrepared = true;
        _analyzedProjects = new();

        var slnPath = WorkspaceViewModel.FileName;
        var slnProjectPaths = File.ReadAllLines(slnPath)
            .Where(line => line.StartsWith("Project("))
            .Select(line =>
            {
                var match = Regex.Match(line, @"""[^""]+"",\s*""([^""]+\.csproj)""");
                return match.Success ? match.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar) : null;
            })
            .Where(path => path != null)
            .Select(path => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(slnPath)!, path!)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allProjects = WorkspaceViewModel.Projects.ToArray();

        if (DateTime.Today == new DateTime(2026, 2, 17))
        {
            allProjects = allProjects
                .Where(e => e.Name.Contains("AdministrationModule") 
                            || e.Name.Contains("CitizenModule") 
                            || e.Name.Contains("Controls")//!! обязательно
                            )
                .ToArray();
        }
        
        foreach (var group in allProjects.GroupBy(e => Path.GetFileNameWithoutExtension(e.FilePath)))
        {
            var projects = group.ToList();
            if (!string.IsNullOrEmpty(projects[0].FilePath) && slnProjectPaths.Contains(Path.GetFullPath(projects[0].FilePath!)))
            {
                _analyzedProjects.Add(new AnalyzerProjectData(this, group.Key, group));
            }
            else
            {
                Trace.TraceWarning(
                    $"AnalyzerWorkspaceData.Prepare: Project '{group.Key}' with path '{projects[0].FilePath}' was not found in solution '{slnPath}'. The project will be skipped.");
            }
        }

        OnPropertyChanged(nameof(AnalyzedProjects));
    }

    public void AddUsed(ISymbol symbol)
    {
        if (symbol == null) throw new ArgumentNullException(nameof(symbol));

        if (symbol is INamedTypeSymbol nt)
        {
            if (UsedTypes.Add(nt))
            {
                AnalyzerState.UsedTypes.Add(nt);

                if (nt.IsRecord)
                {
                    foreach (var member in nt.GetMembers().OfType<IMethodSymbol>())
                    {
                        AddUsed(member);
                    }
                }
            }
        }
        else
        {
            if (UsedMembers.Add(symbol))
            {
                AddUsed(symbol.ContainingType); // если используется member типа то используется и сам тип
                AnalyzerState.UsedMembers.Add(symbol);
            }
        }

    }
}