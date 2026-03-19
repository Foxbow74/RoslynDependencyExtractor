using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SolutionHelper.Tabs;
using SolutionHelper.Extensions;

namespace SolutionHelper.Analyzers;

/// <summary>
/// Собирает все <see cref="INamedTypeSymbol"/> в проекте, исключая те, что помечены определенными атрибутами или являются делегатами.
/// </summary>
public class Analyzer1TypeCollector : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public override string Name => "Collect all types";

    private readonly Regex _tagRegex = new(@"<\s*(\w+):(\w+)", RegexOptions.Compiled);

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.Compilations[0].GlobalNamespace.GetNamespaceTypesRecursive());
    }

    protected override Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols, CancellationToken token)
    {
        HashSet<string> исключенияAttributes = """
                                               GeneratedCodeAttribute
                                               TestClassAttribute
                                               """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        foreach (var type in symbols)
        {
            if (token.IsCancellationRequested) return Task.CompletedTask;

            if (type.IsImplicitlyDeclared || type.TypeKind == TypeKind.Delegate)
            {
                continue;
            }

            if (projectData.AllTypes.Contains(type))
            {
                continue;
            }

            var location = type.GetLocation(projectData.Projects);

            if (location == null) continue;

            if (type.GetAttributes().Any(r => исключенияAttributes.Contains(r.AttributeClass!.Name)))
            {
                continue;
            }

            var doc = projectData.Solution.GetDocument(location.SourceTree)!;
            if (doc.FilePath!.EndsWith(".xaml.cs"))
            {
                var xamlPath = doc.FilePath.Substring(0, doc.FilePath.Length - ".cs".Length);
                if (File.Exists(xamlPath))
                {
                    var xaml = File.ReadAllText(xamlPath);

                    var xamlDoc = XDocument.Parse(xaml, LoadOptions.PreserveWhitespace);
                    if (xamlDoc == null)
                    {
                        throw new Exception("а говорили, такого не бывает");
                    }

                    var match = _tagRegex.Match(xamlDoc.ToString());
                    if (match.Success)
                    {
                        var typeName = match.Groups[2].Value;

                        var baseType = projectData.Compilations[0]
                            .GlobalNamespace
                            .GetNamespaceTypesRecursive()
                            .FirstOrDefault(t => t.Name == typeName);

                        if (baseType != null && baseType.ToDisplayString() != type.ToDisplayString())
                        {
                            AnalyzerState.RegisterBaseType(type, baseType);
                        }
                    }
                }
            }

            projectData.AllTypes.Add(type);
        }

        return Task.CompletedTask;
    }
}