using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class TypeUsageAnalyzer : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public TypeUsageAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas) =>
        SliceBy(projectDatas, d => d.AllTypes.Except(AnalyzerState.UsedTypes));
    
    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols, CancellationToken token)
    {
        foreach (var type in symbols)
        {
            if (token.IsCancellationRequested) return;

            if (!AnalyzerState.UsedTypes.Contains(type))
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
                    projectData.AddUsed(type);
                }
            }
        }

        AddProgress(symbols.Length, projectData);
    }

    private async Task<bool> IsUsed(Solution solution, INamedTypeSymbol type)
    {
        var used = false;

        var references = await SymbolFinder.FindReferencesAsync(type, solution);
        if (type.Name.EndsWith("Attribute") && type.BaseTypes().Any(e => e.ToDisplayString() == "System.Attribute"))
        {
            foreach (var location in references.SelectMany(r=>r.Locations))
            {
                if (location.Location.IsInSource)
                {
                    var document = solution.GetDocument(location.Location.SourceTree);
                    if (document != null)
                    {
                        var semanticModel = await document.GetSemanticModelAsync();
                        var node = location.Location.SourceTree.GetRoot().FindNode(location.Location.SourceSpan);
                        var attributeSyntax = node.FirstAncestorOrSelf<AttributeSyntax>();

                        if (attributeSyntax?.Parent is AttributeListSyntax als)
                        {

                            if (als.Attributes.Any(a =>
                                {
                                    var attrSymbol = semanticModel.GetSymbolInfo(a).Symbol as IMethodSymbol;
                                    return attrSymbol?.ContainingType.Equals(type, SymbolEqualityComparer.Default) == true;
                                }))
                            {
                                return false;
                            }
                        }

                        var target = attributeSyntax?.Parent?.Parent; // Это может быть класс, метод, свойство и т.д.

                        if (target != null)
                        {
                            var symbol = semanticModel.GetDeclaredSymbol(target);
                            if (symbol != null && symbol.GetAttributes().Any(e => e.AttributeClass == type))
                            {
                                return false;
                            }
                        }
                    }

                    used = true;
                    break;
                }
            }
        }
        else
        {
            used = references.Any(r => r.Locations.Any(l => l.Location.IsInSource));
        }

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