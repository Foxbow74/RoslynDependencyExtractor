using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class TypeCollector : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public TypeCollector(bool inOther)
    {
        InOther = inOther;
    }

    private static readonly HashSet<string> ИсключенияAttributes;

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        foreach (var projectData in projectDatas)
        {
            var compilation = projectData.Compilations[0];

            var all = compilation.GlobalNamespace.GetNamespaceTypesRecursive().ToList();
            Total += all.Count;
            Current = 0;

            foreach (var symbols in all.Chunk(ChunkSize))
            {
                yield return (projectData, symbols);
            }
        }
    }

    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols, CancellationToken token)
    {
        foreach (var type in symbols)
        {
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

            if (!type.CheckLocation(projectData.Projects)) continue;

            if (type.Name == "PeriodRule")
            {

            }

            projectData.AllTypes.Add(type);
        }

        AddProgress(symbols.Length, projectData);
    }

    static TypeCollector()
    {
        ИсключенияAttributes = """
                               GeneratedCodeAttribute
                               TestClassAttribute
                               """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();
    }
}