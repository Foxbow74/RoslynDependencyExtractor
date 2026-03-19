using Microsoft.CodeAnalysis;
using SolutionHelper.Extensions;
using SolutionHelper.Infrastructure;
using System.Diagnostics;

namespace SolutionHelper.Analyzers;

public class AnalyzerFXamlMemberUsageCollector : AbstractAnalyzerEx<CachedXamlDocument>
{
    public override string Name => "XAML Member Usage";

    protected override IEnumerable<(AnalyzerProjectData, CachedXamlDocument[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => XamlAnalyzerHelper.EnumerateXamlDocuments(d), 10);
    }

    protected override async Task Process(AnalyzerProjectData projectData, CachedXamlDocument[] xamls, CancellationToken token)
    {
        foreach (var xaml in xamls)
        {
            if (token.IsCancellationRequested) return;

            var result = projectData.Compilations.SelectMany(c => XamlDataContextUsage.GetUsedDataContextProperties(c, xaml, projectData)).ToHashSet();

            foreach (var member in result)
            {
                if (token.IsCancellationRequested) return;

                var symbols = RoslynExtensions.FindPropertyTypeAsync(projectData.Compilations[0], member);
                if (symbols.Count == 0)
                {
                    foreach (var compilation in projectData.Compilations.Skip(1))
                    {
                        symbols.AddRange(RoslynExtensions.FindPropertyTypeAsync(compilation, member));
                    }

                    if (symbols.Count != 0)
                    {
                        Trace.TraceWarning(
                            $"XamlMemberUsageCollector: Symbol lookup inconsistency for member '{member}' in project '{projectData.Name}'. " +
                            "Member was missing from the primary compilation but discovered in a secondary compilation.");
                    }

                }

                if (symbols.Count == 0)
                {
                    var symbol = projectData.AllMembers.FirstOrDefault(e => e.ToDisplayString().Contains(member));
                    if (symbol is IFieldSymbol)
                    {
                        projectData.Data.AddUsed(symbol);
                    }
                    else if(symbol is IPropertySymbol ps)
                    {
                        symbols.Add(ps);
                    }
                }

                foreach (var symbol in symbols.SelectMany(p=>RoslynExtensions.GetOriginalSymbols(p, projectData.Data)))
                {
                    projectData.Data.AddUsed(symbol);
                }
            }

            CollectHandlers(projectData, xaml);
        }
    }

    private static void CollectHandlers(AnalyzerProjectData projectData, CachedXamlDocument xaml)
    {
        if (xaml.Text.Contains("CollectionFilter"))
        {

        }

        var handlers = projectData.Compilations.SelectMany(c => XamlEventUsage.GetUsedEventHandlers(c, xaml, projectData));

        foreach (var (className, handler) in handlers)
        {
            var methodSymbol = projectData.AllMembers
                .OfType<IMethodSymbol>()
                .FirstOrDefault(m => m.Name == handler &&
                                     m.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                                         .Replace("global::", "") == className);

            if (methodSymbol != null)
            {
                projectData.Data.AddUsed(methodSymbol);
            }
        }
    }
}
