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

                if (member == "Katharsis.Administration.Client.Аттестация.PresentationModels.СотрудникТестРезультатВопросWrapper.ВремяОтвета")
                {

                }

                var propertySymbol = await FindPropertyTypeAsync(projectData.Compilations[0], member);
                if (propertySymbol == null)
                {
                    foreach (var compilation in projectData.Compilations.Skip(1))
                    {
                        propertySymbol = await FindPropertyTypeAsync(compilation, member);
                        if (propertySymbol != null)
                        {
                            Debugger.Break();
                        }
                    }
                }

                if (propertySymbol == null)
                {
                    var symbol = projectData.AllMembers.FirstOrDefault(e => e.ToDisplayString().Contains(member));
                    if (symbol is IFieldSymbol)
                    {
                        projectData.AddUsed(symbol);
                    }
                    else
                    {
                        propertySymbol = symbol as IPropertySymbol;
                    }
                }

                if(propertySymbol==null) continue;

                foreach (var symbol in RoslynExtensions.GetOriginalSymbols(propertySymbol, projectData.Data))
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
    
    public static async Task<IPropertySymbol?> FindPropertyTypeAsync(Compilation compilation, string fullPath)
    {
        if (compilation == null) throw new ArgumentNullException(nameof(compilation));
        if (string.IsNullOrWhiteSpace(fullPath)) return null;

        // Разделяем на тип и имя свойства
        var lastDot = fullPath.LastIndexOf('.');
        if (lastDot < 0) return null;

        var typeName = fullPath.Substring(0, lastDot);   // "SolutionHelper.MainWindow"
        var propName = fullPath.Substring(lastDot + 1); // "Tabs"

        // ищем сам тип
        var typeSymbol = compilation.GetTypeByMetadataName(typeName);
        if (typeSymbol == null) return null;

        // ищем свойство (с учётом базовых классов)
        var prop = typeSymbol.GetMembers()
                       .OfType<IPropertySymbol>()
                       .FirstOrDefault(p => p.Name == propName)
                   ?? GetPropertyFromBase(typeSymbol, propName);

        return prop?.OriginalDefinition;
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