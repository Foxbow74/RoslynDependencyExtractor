using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Diagnostics;

namespace SolutionHelper.Analyzers;

public class CollectMembersUsedInXaml : AbstractAnalyzer
{
    public override async Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        foreach (var (content, _) in projectData.FindAllXamlFiles())
        {
            if (token.IsCancellationRequested) return;

            var result = projectData.Compilations.SelectMany(c=>XamlDataContextUsage.GetUsedDataContextProperties(c, content)).ToHashSet();

            foreach (var member in result)
            {
                if (token.IsCancellationRequested) return;

                var propertySymbol = await FindPropertyTypeAsync(projectData.Compilations[0], member);
                foreach (var compilation in projectData.Compilations.Skip(1))
                {
                    propertySymbol = await FindPropertyTypeAsync(compilation, member);
                    if (propertySymbol != null)
                    {
                        Debugger.Break();
                    }
                }

                if (propertySymbol == null || !projectData.AllMembers.Contains(propertySymbol)) continue;

                if (propertySymbol.OriginalDefinition!=propertySymbol)
                {
                    Debugger.Break();
                }

                if (propertySymbol.ContainingType != null)
                {
                    if (GlobalInfo.UsedTypes.Add(propertySymbol.ContainingType))
                    {
                        Debugger.Break();
                    }
                }

                GlobalInfo.UsedMembers.Add(propertySymbol);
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

        return prop;
    }

    private static IPropertySymbol? GetPropertyFromBase(ITypeSymbol type, string propName)
    {
        for (var t = type.BaseType; t != null; t = t.BaseType)
        {
            var p = t.GetMembers()
                .OfType<IPropertySymbol>()
                .FirstOrDefault(m => m.Name == propName);
            if (p != null) return p;
        }
        return null;
    }
}