using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using static SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer;

namespace SolutionHelper.Analyzers;

public class PublicMemberCollector : AbstractAnalyzer
{
    public PublicMemberCollector(bool inOther)
    {
        InOther = inOther;
    }
    
    public override async Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        var исключения = """
                         GetGeneratedKnownTypes
                         """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        // 1) Собираем кандидатов (как раньше), но без поиска ссылок
        ConcurrentSymbolHashSet<ISymbol> candidates = [];

        var seen = new HashSet<ISymbol>(SymbolStringComparer<ISymbol>.Instance);

        var add = new HashSet<ISymbol>(SymbolStringComparer<ISymbol>.Instance);

        var total = (float)projectData.AllTypes.Count;
        var current = 0;

        foreach (var type in projectData.AllTypes)
        {
            if (token.IsCancellationRequested) return;

            if (!AnalyzerState.UsedTypes.Contains(type)) continue;

            var baseAndInterfaces = new HashSet<ISymbol>(GetBaseMembers(type).Concat(GetInterfacesMembers(type)), SymbolStringComparer<ISymbol>.Instance);

            var isDependencyObject = false;
            var bt = type.GetBaseType();
            while (bt != null)
            {
                if (bt.ToDisplayString() == "System.Windows.DependencyObject")
                {
                    isDependencyObject = true;
                    break;
                }

                bt = bt.BaseType;
            }

            // публичные и internal методы (кроме .ctor, аксессоров, операторов, деструктора)
            foreach (var methodSymbol in type.GetMembers().OfType<IMethodSymbol>())
            {
                if (methodSymbol.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Public
                    && methodSymbol.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Internal
                    || methodSymbol.IsOverride
                    || methodSymbol.MethodKind == MethodKind.Constructor
                    || methodSymbol.MethodKind == MethodKind.Destructor
                    || methodSymbol.MethodKind == MethodKind.PropertyGet
                    || methodSymbol.MethodKind == MethodKind.PropertySet
                    || methodSymbol.MethodKind == MethodKind.EventAdd
                    || methodSymbol.MethodKind == MethodKind.EventRemove
                    || methodSymbol.MethodKind == MethodKind.UserDefinedOperator
                    || methodSymbol.MethodKind == MethodKind.Conversion)
                    continue;

                if (!methodSymbol.CheckLocation(projectData.Projects)) continue;

                if (methodSymbol.OverriddenMethod != null)
                {
                    continue;
                }

                if (baseAndInterfaces.OfType<IMethodSymbol>().Any(m => AreMethodsEquivalent(m, methodSymbol)))
                {
                    continue;
                }

                if (исключения.Contains(methodSymbol.Name))
                {
                    continue;
                }

                if (methodSymbol.Name == "Виден")
                {
                    if (ImplementsInterfaceMethod(methodSymbol))
                    {

                    }

                }

                add.Add(methodSymbol);
            }

            foreach (var fs in type.GetMembers().OfType<IFieldSymbol>())
            {
                if (fs.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Public
                    && fs.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Internal) continue;

                add.Add(fs);
            }

            // публичные свойства
            foreach (var propertyTemp in type.GetMembers().OfType<IPropertySymbol>())
            {
                if (propertyTemp.OverriddenProperty != null)
                {
                    continue;
                }

                if (!propertyTemp.IsAccessibilityAllow() ||
                    propertyTemp.ExplicitInterfaceImplementations.Length > 0) continue;

                var prop = propertyTemp;

                if (baseAndInterfaces.OfType<IPropertySymbol>().Any(p => ArePropertiesEquivalent(p, prop)))
                {
                    continue;
                }

                if (prop.ToDisplayString() ==
                    "Katharsis.SocialProtect.Administration.НастройкаУведомлений.Views.НастройкаАвтоматическихУведомленийView.HotKeyBindings")
                {

                }

                if (isDependencyObject)
                {
                    var toDel = add.Where(e =>
                            e.Name == "Get" + prop.Name || e.Name == "Set" + prop.Name ||
                            e.Name == prop.Name + "Property")
                        .ToList();
                    foreach (var symbol in toDel)
                    {
                        add.Remove(symbol);
                    }
                }
                
                var ifaceMethods = GetImplementedInterfaceProperties(prop).ToArray();
                if (ifaceMethods.Length > 0)
                {
                    foreach (var im in ifaceMethods)
                    {
                        add.Add(im);
                    }

                    continue;
                }

                add.Add(prop);
            }

            foreach (var symbol in add)
            {
                if (seen.Add(symbol))
                {
                    var tp = symbol.ContainingType;
                    if (projectData.AllTypes.Contains(tp))
                    {
                        candidates.Add(symbol);
                    }
                }
            }

            current++;
            
            projectData.HeaderedData?.Progress.Report($"({current / total:P1})");
        }

        foreach (var symbol in candidates)
        {
            projectData.AllMembers.Add(symbol);
            projectData.Data.AllMembers.Add(symbol);
        }
    }

    bool ImplementsInterfaceMethod(IMethodSymbol method)
    {
        if (method.ExplicitInterfaceImplementations.Length > 0)
            return true;

        var type = method.ContainingType;
        foreach (var iface in type.AllInterfaces)
        {
            foreach (var member in iface.GetMembers().OfType<IMethodSymbol>())
            {
                var impl = type.FindImplementationForInterfaceMember(member) as IMethodSymbol;
                if (impl != null && SymbolEqualityComparer.Default.Equals(impl, method))
                    return true;
            }
        }
        return false;
    }

    private static IEnumerable<IPropertySymbol> GetImplementedInterfaceProperties(IPropertySymbol prop)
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

    private static IEnumerable<ISymbol> GetBaseMembers(INamedTypeSymbol type)
    {
        foreach (var baseType in type.BaseTypes())
        {
            foreach (var member in baseType.GetMembers())
            {
                yield return member;
            }
        }
    }

    private static IEnumerable<ISymbol> GetInterfacesMembers(INamedTypeSymbol type)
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

    bool ArePropertiesEquivalent(IPropertySymbol p1, IPropertySymbol p2)
    {
        if (p1 == null || p2 == null)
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

    bool AreMethodsEquivalent(IMethodSymbol m1, IMethodSymbol m2)
    {
        if (m1 == null || m2 == null)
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
}