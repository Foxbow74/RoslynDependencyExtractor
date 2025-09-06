using Microsoft.CodeAnalysis;
using SolutionHelper.Tabs;
using System.IO;

namespace SolutionHelper.Infrastructure;

public static class RoslynExtensions
{
    public static bool IsAccessibilityAllow(this ISymbol symbol)
    {
        const Microsoft.CodeAnalysis.Accessibility accessibility = Microsoft.CodeAnalysis.Accessibility.Internal |
                                                       Microsoft.CodeAnalysis.Accessibility.Public |
                                                       Microsoft.CodeAnalysis.Accessibility.Protected;
        return (accessibility & symbol.DeclaredAccessibility) != 0;
    }

    public static bool CheckLocation(this ISymbol symbol, params Project[] projects)
    {
        return symbol.GetLocation(projects)!=null;
    }

    public static Location? GetLocation(this ISymbol symbol, params Project[] projects)
    {
        var location = symbol.Locations.FirstOrDefault(l => l is { IsInSource: true, SourceTree: not null });
        if (location != null)
        {
            var doc = projects[0].Solution.GetDocument(location.SourceTree);
            if (doc != null && projects.Contains(doc.Project))
            {
                if (projects.Any(p => location.SourceTree.FilePath.StartsWith(Path.GetDirectoryName(p.FilePath)!)))
                {
                    if (doc is { FilePath: not null } && doc.FilePath.EndsWith(".g.cs")) return null;

                    return location;
                }
            }
        }

        return null;
    }

    public static IEnumerable<INamedTypeSymbol> GetNamespaceTypesRecursive(this INamespaceSymbol namespaceSymbol)
    {
        foreach (var type in namespaceSymbol.GetTypeMembers())
        {
            yield return type;
            foreach (var nested in GetAllNestedTypes(type))
                yield return nested;
        }
        foreach (var ns in namespaceSymbol.GetNamespaceMembers())
        {
            foreach (var type in GetNamespaceTypesRecursive(ns))
                yield return type;
        }
    }

    private static IEnumerable<INamedTypeSymbol> GetAllNestedTypes(INamedTypeSymbol type)
    {
        foreach (var nested in type.GetTypeMembers())
        {
            yield return nested;
            foreach (var deeper in GetAllNestedTypes(nested))
                yield return deeper;
        }
    }

    public static bool EqualsTo(this ISymbol? x, ISymbol? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        if (x.Kind != y.Kind) return false;
        return x.ToDisplayString() == y.ToDisplayString();
    }
    
    public static IEnumerable<(string content, string fileName)> FindAllXamlFiles(this string projectFilePath, IEnumerable<MetadataReference> metadataReference, bool includeReferences = false) =>
        XamlFileHelper.FindAllXamlFiles(projectFilePath, metadataReference, includeReferences);


    public static bool InheritsFromOrEquals(this INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        foreach (var bt in type.BaseTypes())
        {
            if (bt.EqualsTo(baseType))
                return true;
        }
        return false;
    }
}
