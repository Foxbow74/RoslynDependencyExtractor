using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using static SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer;

namespace SolutionHelper.Analyzers;

public class MembersCollector : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public MembersCollector(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override async Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] items, CancellationToken token)
    {
        var исключения = """
                         GetGeneratedKnownTypes
                         """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        // 1) Собираем кандидатов (как раньше), но без поиска ссылок
        ConcurrentSymbolHashSet<ISymbol> candidates = [];

        var seen = new HashSet<ISymbol>(SymbolStringComparer<ISymbol>.Instance);

        var add = new HashSet<ISymbol>(SymbolStringComparer<ISymbol>.Instance);

        foreach (var type in items)
        {
            if (token.IsCancellationRequested) return;

            if (!AnalyzerState.UsedTypes.Contains(type)) continue;

            var baseAndInterfaces = new HashSet<ISymbol>(RoslynExtensions.GetBaseMembers(type).Concat(RoslynExtensions.GetInterfacesMembers(type)), SymbolStringComparer<ISymbol>.Instance);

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
                if (!methodSymbol.IsAccessibilityAllow()
                    || methodSymbol.IsOverride
                    || methodSymbol.MethodKind == MethodKind.Constructor
                    || methodSymbol.MethodKind == MethodKind.SharedConstructor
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

                if (baseAndInterfaces.OfType<IMethodSymbol>().Any(m => RoslynExtensions.AreMethodsEquivalent(m, methodSymbol)))
                {
                    continue;
                }

                if (исключения.Contains(methodSymbol.Name))
                {
                    continue;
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

                if (baseAndInterfaces.OfType<IPropertySymbol>().Any(p => RoslynExtensions.ArePropertiesEquivalent(p, prop)))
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
        }

        foreach (var symbol in candidates)
        {
            projectData.AllMembers.Add(symbol);
            projectData.Data.AllMembers.Add(symbol);
        }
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
    
}