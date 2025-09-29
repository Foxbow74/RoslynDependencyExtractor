using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class TypeSymbolCollector : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public override string Name => "Type Symbols";
    private static readonly HashSet<string> ИсключенияAttributes;

    private readonly Regex _tagRegex = new(@"<\s*(\w+):(\w+)", RegexOptions.Compiled);

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.Compilations[0].GlobalNamespace.GetNamespaceTypesRecursive());
    }

    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols, CancellationToken token)
    {
        foreach (var type in symbols)
        {
            if (type.IsName("UnusedNestedClass"))
            {

            }

            if (token.IsCancellationRequested) return;

            if (type.GetAttributes().Any(r => ИсключенияAttributes.Contains(r.AttributeClass!.Name)))
            {
                continue;
            }

            if (projectData.AllTypes.Contains(type))
            {
                continue;
            }

            if (type.IsImplicitlyDeclared || type.TypeKind == TypeKind.Delegate)
            {
                continue;
            }

            if (!type.IsAccessibilityAllow()) continue;

            var location = type.GetLocation(projectData.Projects);

            if (location == null) continue;

            if (!location.SourceTree!.FilePath.StartsWith(projectData.Data.WorkspaceViewModel.Directory))
            {
                //continue;
            }

            var doc = projectData.Solution.GetDocument(location.SourceTree)!;
            if (doc.FilePath!.EndsWith(".xaml.cs"))
            {
                var xamlPath = doc.FilePath.Substring(0, doc.FilePath.Length - ".cs".Length);
                if (File.Exists(xamlPath))
                {
                    var xaml = File.ReadAllText(xamlPath);

                    var xamlDoc = XDocument.Parse(xaml, LoadOptions.PreserveWhitespace);
                    if (xamlDoc != null)
                    {
                        var root = xamlDoc ?? throw new InvalidOperationException("XAML root not found");

                        var match = _tagRegex.Match(root.ToString());
                        if (match.Success)
                        {
                            var typeName = match.Groups[2].Value;
                            
                            var baseType = projectData.Compilations[0]
                                .GlobalNamespace
                                .GetNamespaceTypesRecursive()
                                .FirstOrDefault(t => t.Name == typeName);

                            if (baseType != null && baseType!= type)
                            {
                                AnalyzerState.RegisterBaseType(type, baseType);
                            }
                            else
                            {

                            }
                        }
                    }
                    else
                    {

                    }
                }
            }

            projectData.AllTypes.Add(type);
        }

        AddProgress(symbols.Length, projectData);
    }

    static TypeSymbolCollector()
    {
        ИсключенияAttributes = """
                               GeneratedCodeAttribute
                               TestClassAttribute
                               """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }
}