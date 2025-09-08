using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Diagnostics;

namespace SolutionHelper.Analyzers;

public class XamlMemberUsageCollector : AbstractAnalyzerEx<string>
{
    public XamlMemberUsageCollector(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, string[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => XamlAnalyzerHelper.EnumerateXamlDocuments(d));
    }

    protected override async Task Process(AnalyzerProjectData projectData, string[] xamls, CancellationToken token)
    {
        foreach (var xaml in xamls)
        {
            if (token.IsCancellationRequested) return;

            var result = projectData.Compilations.SelectMany(c => XamlDataContextUsage.GetUsedDataContextProperties(c, xaml)).ToHashSet();
            var handlers = projectData.Compilations.SelectMany(c => XamlEventUsage.GetUsedEventHandlers(c, xaml, projectData));

            foreach (var member in result)
            {
                if (token.IsCancellationRequested) return;

                var symbols = FindPropertyTypeAsync(projectData.Compilations[0], member).ToList();
                if (symbols.Count == 0)
                {
                    foreach (var compilation in projectData.Compilations.Skip(1))
                    {
                        symbols.AddRange(FindPropertyTypeAsync(compilation, member));
                    }

                    if (symbols.Count != 0)
                    {
                        Debugger.Break();
                    }

                }

                if (symbols.Count == 0)
                {
                    var symbol = projectData.AllMembers.FirstOrDefault(e => e.ToDisplayString().Contains(member));
                    if (symbol is IFieldSymbol)
                    {
                        projectData.AddUsed(symbol);
                    }
                    else if(symbol is IPropertySymbol ps)
                    {
                        symbols.Add(ps);
                    }
                }

                foreach (var symbol in symbols.SelectMany(p=>RoslynExtensions.GetOriginalSymbols(p, projectData.Data)))
                {
                    projectData.AddUsed(symbol);
                }
            }


            foreach (var (className, handler) in handlers)
            {
                if (token.IsCancellationRequested) return;

                var methodSymbol = projectData.AllMembers
                    .OfType<IMethodSymbol>()
                    .FirstOrDefault(m => m.Name == handler &&
                                         m.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                                         .Replace("global::", "") == className);

                if (methodSymbol != null)
                {
                    projectData.AddUsed(methodSymbol);
                }
            }
        }
    }
    
    public static IEnumerable<ISymbol> FindPropertyTypeAsync(Compilation compilation, string fullPath)
    {
        if (compilation == null) throw new ArgumentNullException(nameof(compilation));
        if (string.IsNullOrWhiteSpace(fullPath)) yield break;

        // Разделяем на тип и имя свойства
        var lastDot = fullPath.LastIndexOf('.');
        if (lastDot < 0) yield break;

        var typeName = fullPath.Substring(0, lastDot);   // "SolutionHelper.MainWindow"
        var propName = fullPath.Substring(lastDot + 1); // "Tabs"

        // ищем сам тип
        var typeSymbol = compilation.GetTypeByMetadataName(typeName);
        
        // ищем свойство (с учётом базовых классов)
        ISymbol? symbol = null;

        if (typeSymbol != null)
        {
            symbol = typeSymbol.GetMembers()
                         .FirstOrDefault(p => p.Name == propName)
                     ?? GetPropertyFromBase(typeSymbol, propName); 
        }

        if (symbol == null)
        {
            var type = compilation.GetTypeByMetadataName(typeName);

            if (type != null)
            {
                foreach (var member in type.GetMembers(propName))
                {
                    symbol = member;
                    yield return member.OriginalDefinition;
                }

            }

            if (symbol == null)
            {
                var subs = FindPropertyTypeAsync(compilation, typeName).ToList();
                foreach (var sub in subs.OfType<IPropertySymbol>())
                {
                    foreach (var member in sub.Type.GetMembers(propName))
                    {
                        yield return member.OriginalDefinition;
                    }
                }
                foreach (var sub in subs.OfType<IFieldSymbol>())
                {
                    foreach (var member in sub.Type.GetMembers(propName))
                    {
                        yield return member.OriginalDefinition;
                    }
                }
            }
        }
        else
        {
            yield return symbol.OriginalDefinition;
        }
    }

    private static IPropertySymbol? GetPropertyFromBase(INamedTypeSymbol? type, string propName)
    {
        if (type != null)
        {
            for (var t = type.GetBaseType(); t != null; t = t.GetBaseType())
            {
                var p = t.GetMembers()
                    .OfType<IPropertySymbol>()
                    .FirstOrDefault(m => m.Name == propName);
                if (p != null) return p;
            }
        }

        return null;
    }
}