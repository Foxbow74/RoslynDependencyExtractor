using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class CheckTypeUsage : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public CheckTypeUsage(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        foreach (var tuple in projectDatas.SelectMany(data => data.AllTypes.Except(GlobalInfo.UsedTypes).Chunk(ChunkSize).Select(c => (data, c))))
        {
            yield return tuple;
        }
    }
    
    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols, CancellationToken token)
    {
        foreach (var type in symbols)
        {
            if (token.IsCancellationRequested) return;

            if (!GlobalInfo.UsedTypes.Contains(type))
            {
                // Пропускаем типы, которые предположительно используются в XAML или по исключениям
                var used = false;

                if (!used)
                {
                    if (await IsUsed(projectData.Solution, type))
                    {
                        used = true;
                    }
                }

                if (used)
                {
                    GlobalInfo.UsedTypes.Add(type);
                }
                else
                {
                    //var usedIn = new List<Solution>();
                    //foreach (var addAnalyzerData in projectData.Data.OtherAnalyzerDatas)
                    //{
                    //    foreach (var addProject in addAnalyzerData.AnalyzedProjects)
                    //    {
                    //        foreach (var addProjectProject in addProject.Projects)
                    //        {
                    //            var addCompilation = addAnalyzerData.GetCompilation(addProjectProject);
                    //            var localType = addCompilation.GetTypeByMetadataName(type.ToDisplayString());
                    //            if (localType != null)
                    //            {
                    //                if (await IsUsed(addAnalyzerData.Solution, localType))
                    //                {
                    //                    usedIn.Add(addAnalyzerData.Solution);
                    //                    break;
                    //                }
                    //            }
                    //        }
                    //    }
                    //}

                    //if (usedIn.Count > 0)
                    //{
                    //    projectData.UseOther.Add(type, usedIn);
                    //}
                }
            }
        }

        AddProgress(symbols.Length, projectData);
    }

    private async Task<bool> IsUsed(Solution solution, INamedTypeSymbol type)
    {
        var references = await SymbolFinder.FindReferencesAsync(type, solution);
        var used = references.Any(r => r.Locations.Any(l => l.Location.IsInSource));

        // Если статический класс — ищем использование его публичных методов
        if (!used && type is { IsStatic: true, TypeKind: TypeKind.Class })
        {
            foreach (var member in type.GetMembers().OfType<IMethodSymbol>().Where(m => m.IsAccessibilityAllow()))
            {
                var methodReferences = await SymbolFinder.FindReferencesAsync(member, solution);
                if (methodReferences.Any(r => r.Locations.Any(l => l.Location.IsInSource)))
                {
                    used = true;
                    break;
                }
            }
        }

        if (!used)
        {
            foreach (var field in type.GetMembers().OfType<IFieldSymbol>().Where(f => f.IsAccessibilityAllow() && f.IsStatic))
            {
                var fieldReferences = await SymbolFinder.FindReferencesAsync(field, solution);
                if (fieldReferences.Any(r => r.Locations.Any(l => l.Location.IsInSource)))
                {
                    used = true;
                    break;
                }
            }
        }

        return used;
    }
}