using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Windows.Input;
using Document = Microsoft.CodeAnalysis.Document;

namespace SolutionHelper.Tabs;

public class SnapshotTabViewModel : AbstractWorkTabViewModel, IHasTick
{
    private List<INamedTypeSymbol> _types = new();
    private string _typeName;
    private string _projectName;
    private string? _methodName;
    private List<string> _typeNameSuggestions = new();
    private List<string> _methodNames = new();
    private HashSet<Document> _docs;

    public SnapshotTabViewModel(WorkspaceViewModel workspaceViewModel) : base(workspaceViewModel)
    {
        SaveAsMdCommand = new DelegateCommand(_ => SaveAsMd(), _=> _docs != null);
        PromptCommand = new DelegateCommand(_ => ExecutePromptCommand(new Progress<string>(Report)), _ => _docs != null);

        Projects = WorkspaceViewModel.Workspace.CurrentSolution.Projects.
            Select(p => p.Name)
            .OrderBy(n => n)
            .ToList();
    }

    protected override bool CanExecuteCommand()
    {
        return base.CanExecuteCommand() && MethodName != null;
    }

    public List<string> Projects { get; }
    public List<string> TypeNameSuggestions
    {
        get => _typeNameSuggestions;
        private set => SetValue(ref _typeNameSuggestions, value);
    }
    public List<string> MethodNames
    {
        get => _methodNames;
        private set => SetValue(ref _methodNames, value);
    }

    public string TypeName
    {
        get => _typeName;
        set
        {
            if (SetValue(ref _typeName, value))
            {
                MethodName = null;
                UpdateMethodNames();
                UpdateTypeNameSuggestions();
            }
        }
    }

    public string? MethodName
    {
        get => _methodName;
        set
        {
            if (SetValue(ref _methodName, value))
            {
                _docs = null;
                Command.RaiseCanExecuteChanged();
            }
        }
    }

    public string ProjectName
    {
        get => _projectName;
        set
        {
            if (SetValue(ref _projectName, value))
            {
                TypeName = null;
                Task.Run(PrepareAsync);
            }
        }
    }

    public ICommand SaveAsMdCommand { get; }
    public ICommand PromptCommand { get; }
    public override string Title => "Snapshot";

    private async Task PrepareAsync()
    {
        IProgress<string> progress = new Progress<string>(UpdateReport);
        progress.Report("Prepare data");

        var solution = WorkspaceViewModel.Workspace.CurrentSolution;
        var project = solution.Projects.FirstOrDefault(p => p.Name == ProjectName);
        if (project == null) return;

        progress.Report($"Compile project: {project.Name}");
        
        var compilation = await project.GetCompilationAsync();
        if (compilation == null) return;

        var types = compilation.GlobalNamespace.GetNamespaceTypesRecursive()
            .Where(type =>
                !string.IsNullOrWhiteSpace(type.Name) &&
                !type.IsImplicitlyDeclared &&
                type.TypeKind != TypeKind.Delegate &&
                type.TypeKind != TypeKind.Enum &&
                type.CheckLocation(project))
            .ToSymbolHashSet();

        progress.Report($"Найдено {types.Count} типов.");
        _types = types.ToList();

        var prefix = ProjectName + ".";
        TypeNameSuggestions = types.Select(t => t.ToDisplayString())
            .Select(s => s.StartsWith(prefix) ? s.Substring(prefix.Length) : s)
            .OrderBy(t => t)
            .ToList();
    }

    private void UpdateReport(string s)
    {
        _last = s;
        AnalyzerState.EnqueueTick(this);
    }

    private void ExecutePromptCommand(IProgress<string> progress)
    {
        var type = _types.FirstOrDefault(r => r.ToDisplayString().EndsWith(_typeName));

        var name = Transliterate($"{TypeName}_{MethodName}");

        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine(@$"Файл {name}.md содержит {_docs.Count} C# файлов, каждый из которых начинается с заголовка: ### File: <путь\имя_файла>.

Нужно проанализировать, что делает метод {MethodName} в классе {type}");

        sb.AppendLine();

        foreach (var doc in _docs.OrderBy(s=>s.FilePath))
        {
            var relativePath = WorkspaceViewModel.GetRelativePath(doc.FilePath);
            sb.AppendLine(" - " + relativePath);
        }

        progress.Report(sb.ToString());
    }

    protected override async Task ExecuteAsync(IProgress<string> progress)
    {
        if (string.IsNullOrWhiteSpace(TypeName))
        {
            progress.Report("Пожалуйста, введите полное имя типа (например, Namespace.MyClass).");
            return;
        }
        if (string.IsNullOrWhiteSpace(MethodName))
        {
            progress.Report("Пожалуйста, введите имя метода.");
            return;
        }

        var solution = WorkspaceViewModel.Workspace.CurrentSolution;
        var type = _types.FirstOrDefault(r => r.ToDisplayString().EndsWith(_typeName));
        if (type == null)
        {
            progress.Report("Type not found.");
            return;
        }

        foreach (var project in solution.Projects)
        {
            progress.Report("Анализ " + project.Name);

            var compilation = await project.GetCompilationAsync();
            if (compilation == null) continue;

            var typeSymbol = compilation.GetTypeByMetadataName(type.ToDisplayString());
            if (typeSymbol == null) continue;

            progress.Report($"Found type: {typeSymbol}");
            var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            _docs = new HashSet<Document>();
            var docCache = new ConcurrentDictionary<DocumentId, (SyntaxNode root, SemanticModel? model)>();

            var loc = typeSymbol.GetLocation(project);

            if(loc!=null)
            {
                var tree = loc.SourceTree!;
                var doc = project.Solution.GetDocument(tree)!;

                var model = await doc.GetSemanticModelAsync();
                var root = await tree.GetRootAsync();

                if (root.FindNode(loc.SourceSpan) is TypeDeclarationSyntax typeNode)
                {
                    var methods = typeNode.DescendantNodes().OfType<MethodDeclarationSyntax>()
                        .Where(m => m.Identifier.Text == MethodName);

                    foreach (var method in methods)
                    {
                        var walker = new SymbolDependencyWalker(model, project, visited, _docs, 1, progress, docCache);
                        walker.Visit(method);
                        await walker.WhenCompleted;
                    }

                    _docs.Add(doc);
                }
            }

            var writer = new StringBuilder();

            foreach (var doc in _docs.DistinctBy(d => d.FilePath))
            {
                var sourceText = await doc.GetTextAsync();
                var relativePath = WorkspaceViewModel.GetRelativePath(doc.FilePath);
                writer.AppendLine($"### File: {relativePath}");
                writer.AppendLine("```csharp");
                writer.AppendLine();
                foreach (var line in sourceText.Lines)
                {
                    writer.AppendLine("    " + line);
                }
                
                writer.AppendLine();
                writer.AppendLine("```");
                writer.AppendLine();
            }

            progress.Report(writer.ToString());
            return;
        }

        progress.Report("Type not found.");
    }

    private void UpdateMethodNames()
    {
        if (_typeName != null)
        {
            var type = _types.FirstOrDefault(r => r.ToDisplayString().EndsWith(_typeName));
            MethodNames = type != null
                ? type.GetMembers()
                    .Where(m => m.Kind == SymbolKind.Method && !m.IsImplicitlyDeclared)
                    .Select(m => m.Name)
                    .Distinct()
                    .OrderBy(n => n)
                    .ToList()
                : new List<string>();
        }
        else
        {
            MethodNames = new List<string>();
        }
    }

    private void UpdateTypeNameSuggestions()
    {
        if(TypeNameSuggestions.Contains(TypeName)) return;

        if (!string.IsNullOrWhiteSpace(TypeName))
        {
            TypeNameSuggestions = _types
                .Where(t => t.ToDisplayString().Contains(TypeName, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.ToDisplayString())
                .Take(20)
                .ToList();
        }
        else
        {
            TypeNameSuggestions = _types
                .Select(t => t.ToDisplayString())
                .Take(20)
                .ToList();
        }
    }

    private void SaveAsMd()
    {
        var name = Transliterate($"{TypeName}_{MethodName}");
        
        var text = TextEditor?.Text;
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Markdown files (*.md)|*.md|All files (*.*)|*.*",
            DefaultExt = "md",
            FileName = $"{name}.md"
        };

        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, text);
        }
    }

    public static string Transliterate(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var map = new Dictionary<char, string>
        {
            ['А'] = "A",
            ['Б'] = "B",
            ['В'] = "V",
            ['Г'] = "G",
            ['Д'] = "D",
            ['Е'] = "E",
            ['Ё'] = "E",
            ['Ж'] = "Zh",
            ['З'] = "Z",
            ['И'] = "I",
            ['Й'] = "Y",
            ['К'] = "K",
            ['Л'] = "L",
            ['М'] = "M",
            ['Н'] = "N",
            ['О'] = "O",
            ['П'] = "P",
            ['Р'] = "R",
            ['С'] = "S",
            ['Т'] = "T",
            ['У'] = "U",
            ['Ф'] = "F",
            ['Х'] = "Kh",
            ['Ц'] = "Ts",
            ['Ч'] = "Ch",
            ['Ш'] = "Sh",
            ['Щ'] = "Shch",
            ['Ъ'] = "",
            ['Ы'] = "Y",
            ['Ь'] = "",
            ['Э'] = "E",
            ['Ю'] = "Yu",
            ['Я'] = "Ya",
            ['а'] = "a",
            ['б'] = "b",
            ['в'] = "v",
            ['г'] = "g",
            ['д'] = "d",
            ['е'] = "e",
            ['ё'] = "e",
            ['ж'] = "zh",
            ['з'] = "z",
            ['и'] = "i",
            ['й'] = "y",
            ['к'] = "k",
            ['л'] = "l",
            ['м'] = "m",
            ['н'] = "n",
            ['о'] = "o",
            ['п'] = "p",
            ['р'] = "r",
            ['с'] = "s",
            ['т'] = "t",
            ['у'] = "u",
            ['ф'] = "f",
            ['х'] = "kh",
            ['ц'] = "ts",
            ['ч'] = "ch",
            ['ш'] = "sh",
            ['щ'] = "shch",
            ['ъ'] = "",
            ['ы'] = "y",
            ['ь'] = "",
            ['э'] = "e",
            ['ю'] = "yu",
            ['я'] = "ya"
        };
        var sb = new StringBuilder(input.Length);
        foreach (var c in input)
            sb.Append(map.TryGetValue(c, out var latin) ? latin : c.ToString());
        return sb.ToString();
    }

    public void Tick()
    {
        Report(_last);
    }
}
