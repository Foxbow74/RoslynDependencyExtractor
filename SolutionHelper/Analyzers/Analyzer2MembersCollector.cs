using System.Windows;
using Microsoft.CodeAnalysis;
using SolutionHelper.Extensions;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using static SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer;

namespace SolutionHelper.Analyzers;

/// <summary>
/// Собирает подходящие члены типов проекта и добавляет их в общий набор членов для последующего анализа.
/// </summary>
public class Analyzer2MembersCollector : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public override string Name => "Collect all type members";

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] items, CancellationToken token)
    {
        var исключения = """
                         GetGeneratedKnownTypes
                         """.Split([',', ' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).ToHashSet();

        // 1) Собираем кандидатов (как раньше), но без поиска ссылок
        ConcurrentSymbolHashSet<ISymbol> candidates = [];

        var seen = new HashSet<ISymbol>(SymbolStringComparer<ISymbol>.Instance);

        var toAdd = new HashSet<ISymbol>(SymbolStringComparer<ISymbol>.Instance);

        foreach (var type in items)
        {
            if (token.IsCancellationRequested) return Task.CompletedTask;

            var membersOfType = type.GetMembers();
            //var hasAttributedMembers = membersOfType.Any(m => m.GetAttributes().Length > 0);

            var baseAndInterfaces = new HashSet<ISymbol>(RoslynExtensions.GetBaseMembers(type).Concat(RoslynExtensions.GetInterfacesMembers(type)), SymbolStringComparer<ISymbol>.Instance);

            // публичные и internal методы (кроме .ctor, аксессоров, операторов, деструктора)
            foreach (var methodSymbol in membersOfType.OfType<IMethodSymbol>())
            {
                if (!methodSymbol.IsAccessibilityAllow()) continue;

                // Исключаем методы, которые не добавляют новой информации о типе (по ним не будет переходов в реализации и т.п.) 
                if (methodSymbol.IsOverride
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

                // Исключаем методы, явно реализующие интерфейсные, т.к. по интерфейсным методам будет переход в реализации, а эти методы не добавляют новой информации о типе
                if (methodSymbol.ExplicitInterfaceImplementations.Length > 0) continue;

                // Исключаем методы, не объявленные в коде проекта (например, сгенерированные), т.к. по ним не будет переходов в реализации и т.п.
                if (!methodSymbol.CheckLocation(projectData.Projects)) continue;

                // методы, переопределяющие базовые, не нужны, т.к. они не добавляют новой информации о типе (по ним не будет переходов в реализации и т.п.)
                if (methodSymbol.OverriddenMethod != null) continue;

                // методы, реализующие интерфейсные, не нужны, т.к. по интерфейсным методам будет переход в реализации, а эти методы не добавляют новой информации о типе
                if (baseAndInterfaces.OfType<IMethodSymbol>().Any(m => RoslynExtensions.AreMethodsEquivalent(m, methodSymbol))) continue;

                if (исключения.Contains(methodSymbol.Name)) continue;

                toAdd.Add(methodSymbol);
            }

            foreach (var fs in membersOfType.OfType<IFieldSymbol>())
            {
                // Исключаем приватные поля, их неиспользования показывает и решарпер
                if (fs.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Public && fs.DeclaredAccessibility != Microsoft.CodeAnalysis.Accessibility.Internal) continue;

                if (type.BaseTypes().Any(e => e.ToDisplayString() == typeof(UIElement).FullName)) continue;

                toAdd.Add(fs);
            }

            // публичные свойства
            foreach (var propertySymbol in membersOfType.OfType<IPropertySymbol>())
            {
                if (propertySymbol.OverriddenProperty != null) continue;

                if (!propertySymbol.IsAccessibilityAllow() || propertySymbol.ExplicitInterfaceImplementations.Length > 0) continue;

                var prop = propertySymbol;

                if (baseAndInterfaces.OfType<IPropertySymbol>().Any(p => RoslynExtensions.ArePropertiesEquivalent(p, prop)))
                {
                    continue;
                }

                // Если свойство неявно реализует интерфейсное, то добавляем интерфейсное, а не это свойство, т.к. по интерфейсному будет переход в реализации, а по этому свойству не будет переходов в реализации, и оно не добавляет новой информации о типе
                var ifaceMethods = RoslynExtensions.GetImplementedInterfaceProperties(prop).ToArray();
                if (ifaceMethods.Length > 0)
                {
                    foreach (var im in ifaceMethods)
                    {
                        toAdd.Add(im);
                    }

                    continue;
                }

                toAdd.Add(prop);
            }

            foreach (var symbol in toAdd)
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

        return Task.CompletedTask;
    }
}