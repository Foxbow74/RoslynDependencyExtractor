using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using System.Collections.Immutable;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class TypeUsageAnalyzer : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public override string Name => "Type Usage";
    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas) =>
        SliceBy(projectDatas, d => d.AllTypes.Except(AnalyzerState.UsedTypes));
    
    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] symbols, CancellationToken token)
    {
        foreach (var type in symbols)
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            if (!AnalyzerState.UsedTypes.Contains(type))
            {
                if (await IsUsed(projectData, type, token).ConfigureAwait(false))
                {
                    projectData.AddUsed(type);
                }
            }
        }

        AddProgress(symbols.Length, projectData);
    }

    private async Task<bool> IsUsed(AnalyzerProjectData projectData, INamedTypeSymbol type, CancellationToken token)
    {
        if (type.IsName("NopAction"))
        {

        }

        var used = false;
        var solution = projectData.Solution;

        var allProjects = type.DeclaredAccessibility!=Microsoft.CodeAnalysis.Accessibility.Private?  projectData.Data.AnalyzedProjects: [projectData];

        var references = await projectData.GetReferencesAsync(type, token).ConfigureAwait(false);
        if (type.Name.EndsWith("Attribute") && type.BaseTypes().Any(e => e.ToDisplayString() == "System.Attribute"))
        {
            foreach (var location in references.SelectMany(r => r.Locations))
            {
                token.ThrowIfCancellationRequested();

                if (!location.Location.IsInSource)
                {
                    continue;
                }

                var document = solution.GetDocument(location.Location.SourceTree);
                if (document != null)
                {
                    var semanticModel = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
                    var syntaxRoot = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
                    if (semanticModel != null && syntaxRoot != null)
                    {
                        var node = syntaxRoot.FindNode(location.Location.SourceSpan);
                        var attributeSyntax = node.FirstAncestorOrSelf<AttributeSyntax>();

                        if (attributeSyntax?.Parent is AttributeListSyntax als)
                        {
                            if (als.Attributes.Any(a =>
                                {
                                    var attrSymbol = semanticModel.GetSymbolInfo(a, token).Symbol as IMethodSymbol;
                                    return attrSymbol?.ContainingType.Equals(type, SymbolEqualityComparer.Default) == true;
                                }))
                            {
                                return false;
                            }
                        }

                        var target = attributeSyntax?.Parent?.Parent;

                        if (target != null)
                        {
                            var symbol = semanticModel.GetDeclaredSymbol(target, token);
                            if (symbol != null && symbol.GetAttributes().Any(e => e.AttributeClass == type))
                            {
                                return false;
                            }
                        }
                    }
                }

                used = true;
                break;
            }
        }
        else
        {
            used = HasSourceReference(references);
        }

        if (!used)
        {
            var constructors = type.InstanceConstructors
                .Where(IsConstructorAccessible)
                .Cast<ISymbol>()
                .ToImmutableArray();

            if (!constructors.IsDefaultOrEmpty)
            {
                foreach (var constructor in constructors)
                {
                    token.ThrowIfCancellationRequested();

                    foreach (var project in allProjects)
                    {
                        await PrefetchReferencesAsync(project, constructors, token).ConfigureAwait(false);
                        var constructorReferences = await project.GetReferencesAsync(constructor, token).ConfigureAwait(false);
                        if (HasSourceReference(constructorReferences))
                        {
                            used = true;
                            break;
                        }
                    }
                    
                }
            }
        }


        if (!used && type is { IsStatic: true, TypeKind: TypeKind.Class })
        {
            var methods = type.GetMembers().OfType<IMethodSymbol>().Where(m => m.IsAccessibilityAllow()).ToImmutableArray();
            if (methods.Length > 0)
            {
                foreach (var project in allProjects)
                {
                    await PrefetchReferencesAsync(project, methods.Cast<ISymbol>().ToImmutableArray(), token)
                        .ConfigureAwait(false);

                    foreach (var member in methods)
                    {
                        token.ThrowIfCancellationRequested();

                        var methodReferences = await project.GetReferencesAsync(member, token).ConfigureAwait(false);
                        if (HasSourceReference(methodReferences))
                        {
                            used = true;
                            break;
                        }
                    }
                }
            }
        }

        if (!used)
        {
            var fields = type.GetMembers().OfType<IFieldSymbol>().Where(f => f.IsAccessibilityAllow() && f.IsStatic).ToImmutableArray();
            if (fields.Length > 0)
            {
                foreach (var project in allProjects)
                {
                    await PrefetchReferencesAsync(project, fields.Cast<ISymbol>().ToImmutableArray(), token).ConfigureAwait(false);

                    foreach (var field in fields)
                    {
                        token.ThrowIfCancellationRequested();

                        var fieldReferences = await project.GetReferencesAsync(field, token).ConfigureAwait(false);
                        if (HasSourceReference(fieldReferences))
                        {
                            used = true;
                            break;
                        }
                    }
                }
            }
        }
        
        return used;
    }

    private static bool IsConstructorAccessible(IMethodSymbol constructor)
    {
        return constructor.DeclaredAccessibility switch
        {
            Microsoft.CodeAnalysis.Accessibility.Public or
                Microsoft.CodeAnalysis.Accessibility.Internal or
                Microsoft.CodeAnalysis.Accessibility.Protected or
                Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal or
                Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal or
                Microsoft.CodeAnalysis.Accessibility.NotApplicable => true,
            _ => false,
        };
    }

    private static bool HasSourceReference(ImmutableArray<ReferencedSymbol> references)
    {
        return !references.IsDefaultOrEmpty && references.Any(r => r.Locations.Any(l => l.Location.IsInSource));
    }

    private async Task PrefetchReferencesAsync(AnalyzerProjectData projectData, ImmutableArray<ISymbol> symbols, CancellationToken token)
    {
        if (symbols.IsDefaultOrEmpty)
        {
            return;
        }

        var toFetch = symbols.Where(symbol => !projectData.HasCachedReferences(symbol)).ToImmutableArray();
        if (toFetch.IsDefaultOrEmpty)
        {
            return;
        }

        List<ReferencedSymbol> references = [];
        foreach (var symbol in toFetch)
        {
            references.AddRange(await SymbolFinder
                .FindReferencesAsync(symbol, projectData.Solution, projectData.SourceDocuments,
                    cancellationToken: token).ConfigureAwait(false));
        }

        var grouped = references
            .GroupBy(r => r.Definition, SymbolEqualityComparer.Default)
            .ToDictionary(g => g.Key, g => g.ToImmutableArray(), SymbolEqualityComparer.Default);

        foreach (var pair in grouped)
        {
            projectData.StoreReferences(pair.Key, pair.Value);
        }

        foreach (var symbol in toFetch)
        {
            if (!grouped.ContainsKey(symbol))
            {
                projectData.StoreReferences(symbol, ImmutableArray<ReferencedSymbol>.Empty);
            }
        }
    }
}
