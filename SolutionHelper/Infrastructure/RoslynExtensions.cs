using Microsoft.CodeAnalysis;
using SolutionHelper.Tabs;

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
        if (location is null) return null;

        var doc = projects[0].Solution.GetDocument(location.SourceTree);
        if (doc == null) return null;
        if (doc is { FilePath: not null } && doc.FilePath.EndsWith(".g.cs")) return null;
        return projects.Contains(doc.Project) ? location : null;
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

    static INamedTypeSymbol? ResolveTypeByMetadataName(Compilation c, string metadataName)
        => c.GetTypeByMetadataName(metadataName);

    static INamedTypeSymbol? GetElementType(ITypeSymbol type, Compilation c)
    {
        // Массивы
        if (type is IArrayTypeSymbol arr) return arr.ElementType as INamedTypeSymbol;

        // IEnumerable<T> (через все интерфейсы и базовые)
        foreach (var t in type.AllInterfaces.Prepend(type))
        {
            if (t is INamedTypeSymbol nt && nt.IsGenericType)
            {
                if (nt.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
                    return nt.TypeArguments[0] as INamedTypeSymbol;
            }
        }
        // Попытка по общим коллекциям: IList<T>, ICollection<T>
        var ienum = c.GetTypeByMetadataName("System.Collections.IEnumerable");
        if (ienum != null && type.AllInterfaces.Contains(ienum))
            return null; // негeneric — тип не вывести без x:DataType
        return null;
    }
}
