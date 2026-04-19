using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.IO;

namespace SolutionHelper.Extensions;

using Accessibility = Microsoft.CodeAnalysis.Accessibility;

public static class RoslynExtensions
{
    /// <summary>
    /// Проверяет, что символ имеет допустимый уровень доступа для дальнейшей обработки.
    /// </summary>
    /// <param name="symbol">Символ, для которого выполняется проверка объявленного уровня доступа.</param>
    /// <returns>
    /// <see langword="true"/>, если символ объявлен с уровнем доступа <c>public</c>, <c>protected</c> или <c>internal</c>;
    /// в противном случае — <see langword="false"/>.
    /// </returns>
    public static bool IsAccessibilityAllow(this ISymbol symbol)
    {
        const Accessibility accessibility = Accessibility.Internal | Accessibility.Public | Accessibility.Protected;

        return (accessibility & symbol.DeclaredAccessibility) != 0;
    }

    public static bool CheckLocation(this ISymbol symbol, params Project[] projects)
    {
        return symbol.GetLocation(projects)!=null;
    }

    /// <summary>
    /// Возвращает первую локацию символа, которая соответствует следующим условиям:
    /// - Локация находится в исходном коде.
    /// - Локация принадлежит одному из указанных проектов.
    /// - Локация не является сгенерированным файлом (.g.cs).
    /// </summary>
    /// <param name="symbol"></param>
    /// <param name="projects"></param>
    /// <returns></returns>
    public static Location? GetLocation(this ISymbol symbol, params Project[] projects)
    {
        var location = symbol.Locations.FirstOrDefault(l => l is { IsInSource: true, SourceTree: not null });
        if (location != null)
        {
            var doc = projects[0].Solution.GetDocument(location.SourceTree);
            if (doc != null && projects.Contains(doc.Project))
            {
                if (projects.Any(p => location.SourceTree!.FilePath.StartsWith(Path.GetDirectoryName(p.FilePath)!)))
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
            foreach (var type in ns.GetNamespaceTypesRecursive())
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

    public static IEnumerable<ISymbol> GetOriginalSymbols(ISymbol symbol, AnalyzerWorkspaceData wd)
    {
        ConcurrentSymbolHashSet<ISymbol> lst = [];
        
        symbol = symbol.OriginalDefinition;

        var type = symbol.ContainingType;
        foreach (var member in GetInterfacesMembers(type))
        {
            if (!wd.AllMembers.Contains(member)) continue;

            if (symbol is IMethodSymbol mi && member is IMethodSymbol mi1)
            {
                if (AreMethodsEquivalent(mi, mi1))
                {
                    lst.Add(mi1);
                }
            }
            else if (symbol is IPropertySymbol pi && member is IPropertySymbol pi1)
            {
                if (ArePropertiesEquivalent(pi, pi1))
                {
                    lst.Add(pi1);
                }
            }
        }

        foreach (var member in GetBaseMembers(type))
        {
            if (!wd.AllMembers.Contains(member)) continue;
             
            if (symbol is IMethodSymbol mi && member is IMethodSymbol mi1)
            {
                if (AreMethodsEquivalent(mi, mi1))
                {
                    lst.Add(mi1);
                }
            }
            else if (symbol is IPropertySymbol pi && member is IPropertySymbol pi1)
            {
                if (ArePropertiesEquivalent(pi, pi1))
                {
                    lst.Add(pi1);
                }
            }
        }

        if (lst.Count == 0)
        {
            lst.Add(symbol);
        }

        return lst;
    }


    public static IEnumerable<ISymbol> GetBaseMembers(INamedTypeSymbol type)
    {
        foreach (var baseType in type.BaseTypes())
        {
            foreach (var member in baseType.GetMembers())
            {
                yield return member;
            }
        }
    }

    public static IEnumerable<ISymbol> GetInterfacesMembers(INamedTypeSymbol type)
    {
        foreach (var typeInterface in type.Interfaces)
        {
            foreach (var member in typeInterface.GetMembers())
            {
                yield return member;
            }

            foreach (var member in GetInterfacesMembers(typeInterface))
            {
                yield return member;
            }
        }
    }
    
    public static bool ArePropertiesEquivalent(IPropertySymbol p1, IPropertySymbol p2)
    {
        if (p1 == null || p2 == null)
            return false;

        if (p1.Name.CompareTo(p2.Name) != 0)
            return false;

        if (p1.Equals(p2))
            return false;

        if (p1.Parameters.Length != p2.Parameters.Length)
            return false;

        for (int i = 0; i < p1.Parameters.Length; i++)
        {
            var param1 = p1.Parameters[i];
            var param2 = p2.Parameters[i];
            if (!param1.Type.EqualsTo(param2.Type) || param1.RefKind != param2.RefKind)
                return false;
        }

        if (p1.IsStatic != p2.IsStatic)
            return false;

        if (p1.DeclaredAccessibility != p2.DeclaredAccessibility)
            return false;

        // Можно добавить сравнение ContainingType, IsIndexer, ExplicitInterfaceImplementations и т.д.

        return true;
    }

    public static bool AreMethodsEquivalent(IMethodSymbol m1, IMethodSymbol m2)
    {
        if (m1 == null || m2 == null)
            return false;

        if (m1.Name.CompareTo(m2.Name) != 0)
            return false;

        if (!m1.ReturnType.EqualsTo(m2.ReturnType))
            return false;

        if (m1.Parameters.Length != m2.Parameters.Length)
            return false;

        for (int i = 0; i < m1.Parameters.Length; i++)
        {
            var p1 = m1.Parameters[i];
            var p2 = m2.Parameters[i];
            if (!p1.Type.EqualsTo(p2.Type))
                return false;
            if (p1.RefKind != p2.RefKind)
                return false;
        }

        if (m1.IsGenericMethod != m2.IsGenericMethod)
            return false;

        if (m1.IsGenericMethod)
        {
            if (m1.TypeParameters.Length != m2.TypeParameters.Length)
                return false;
        }

        // Можно добавить сравнение статичности, accessibility и т.д. по необходимости

        return true;
    }


    public static IEnumerable<ISymbol> GetSymbolsInType(INamedTypeSymbol? type, string propName)
    {
        foreach (var baseType in type.SelfAndBaseTypes())
        {
            var symbol = baseType.GetMembers()
                .FirstOrDefault(m => m.Name == propName);
            if (symbol != null)
            {
                yield return symbol;
            }
        }
    }


    public static ConcurrentSymbolHashSet<ISymbol> FindPropertyTypeAsync(Compilation compilation, string fullPath)
    {
        ConcurrentSymbolHashSet<ISymbol> symbols = [];

        if (compilation == null) throw new ArgumentNullException(nameof(compilation));
        if (string.IsNullOrWhiteSpace(fullPath)) return symbols;

        // Разделяем на тип и имя свойства
        var lastDot = fullPath.LastIndexOf('.');
        if (lastDot < 0) return symbols;

        var typeName = fullPath.Substring(0, lastDot);   // "SolutionHelper.MainWindow"
        var propName = fullPath.Substring(lastDot + 1); // "Tabs"

        // ищем сам тип
        var typeSymbol = compilation.GetTypeByMetadataName(typeName);

        if (typeSymbol != null)
        {
            symbols = GetSymbolsInType(typeSymbol, propName).ToSymbolHashSet();
        }

        if (symbols.Count == 0)
        {
            var type = compilation.GetTypeByMetadataName(typeName);

            if (type != null)
            {
                foreach (var member in type.GetMembers(propName))
                {
                    symbols.Add(member);
                }
            }

            if (symbols.Count == 0)
            {
                var subs = FindPropertyTypeAsync(compilation, typeName);
                foreach (var sub in subs.OfType<IPropertySymbol>())
                {
                    foreach (var member in sub.Type.GetMembers(propName))
                    {
                        symbols.Add(member.OriginalDefinition);
                    }
                }
                foreach (var sub in subs.OfType<IFieldSymbol>())
                {
                    foreach (var member in sub.Type.GetMembers(propName))
                    {
                        symbols.Add(member.OriginalDefinition);
                    }
                }
            }
        }

        return symbols;
    }

    public static IEnumerable<IPropertySymbol> GetImplementedInterfaceProperties(IPropertySymbol prop)
    {
        var type = prop.ContainingType;

        // 1) Явные реализации
        foreach (var e in prop.ExplicitInterfaceImplementations)
            yield return e;

        // 2) Неявные реализации: проходим ВСЕ сконструированные интерфейсы
        foreach (var iface in type.AllInterfaces)
        {
            foreach (var m in iface.GetMembers().OfType<IPropertySymbol>())
            {
                // Кто реально реализует m в данном классе?
                var impl = type.FindImplementationForInterfaceMember(m) as IPropertySymbol;
                if (!prop.EqualsTo(impl))
                    continue;

                // Убедимся, что требуемые аксессоры покрыты
                if (m.GetMethod != null && prop.GetMethod == null) continue;
                if (m.SetMethod != null && prop.SetMethod == null) continue;

                yield return m;
            }
        }
    }

    public static bool IsSelfReference(this SemanticModel semanticModel, ISymbol referencedSymbol,
        SyntaxNode originNode, CancellationToken token)
    {
        var enclosing = semanticModel.GetEnclosingSymbol(originNode.SpanStart, token);
        if (enclosing is null)
        {
            return false;
        }

        var enclosingComparable = GetComparableSymbol(enclosing);
        var referencedComparable = GetComparableSymbol(referencedSymbol);
        return SymbolEqualityComparer.Default.Equals(enclosingComparable, referencedComparable);
    }

    public static bool IsSelfReferenceEx(this SemanticModel semanticModel, ISymbol referencedSymbol,
        SyntaxNode originNode, CancellationToken token)
    {
        var enclosing = semanticModel.GetEnclosingSymbol(originNode.SpanStart, token);
        if (enclosing is null)
        {
            return false;
        }

        if (enclosing.ContainingType != null)
        {
            if (referencedSymbol is INamedTypeSymbol)
            {
                if (enclosing.ContainingType.SelfAndBaseTypes().Any(tp => tp.EqualsTo(referencedSymbol)))
                {
                    return true;
                }
            }
            else if (referencedSymbol.ContainingType is {} t)
            {
                if (enclosing.ContainingType.SelfAndBaseTypes().Any(tp => tp.EqualsTo(t)))
                {
                    return true;
                }
            }
        }

        var enclosingComparable = GetComparableSymbol(enclosing);
        var referencedComparable = GetComparableSymbol(referencedSymbol);
        return SymbolEqualityComparer.Default.Equals(enclosingComparable, referencedComparable);
    }


    private static ISymbol GetComparableSymbol(ISymbol symbol)
    {
        if (symbol is IMethodSymbol { AssociatedSymbol: { } associated })
        {
            return associated.OriginalDefinition;
        }

        return symbol.OriginalDefinition;
    }

#if DEBUG
    public static bool IsName(this ISymbol? symbol, string expected)
    {
        if(symbol==null) return false;
        if (symbol.ToDisplayString().Contains(expected)) return true;
        return false;
    }
#else 
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool IsName(this ISymbol? symbol, string expected)
    {
        return false;
    }
#endif
}