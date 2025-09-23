using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class TypeReflectionUsageAnalyzer : AbstractAnalyzerEx<INamedTypeSymbol>
{
    private readonly ReflectionUsageRule[] _rules =
    {
        new(AnalyzerState.UsedAsAssignableFrom, static (type, baseSymbol) =>
            type.AllInterfaces.Any(e => e.EqualsTo(baseSymbol)) || type.InheritsFromOrEquals(baseSymbol)),
        new(AnalyzerState.UsedAsSubclassOf, static (type, baseSymbol) =>
            type.InheritsFromOrEquals(baseSymbol))
    };

    public override string Name => "Type Reflection Usage Analyzer";

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(
        IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override Task Process(
        AnalyzerProjectData projectData,
        INamedTypeSymbol[] chunk,
        CancellationToken token)
    {
        foreach (var type in chunk)
        {
            if (token.IsCancellationRequested)
            {
                break;
            }

            if (MatchesAnyRule(type))
            {
                projectData.AddUsed(type);
            }
        }

        AddProgress(chunk.Length, projectData);

        return Task.CompletedTask;
    }

    private bool MatchesAnyRule(INamedTypeSymbol type)
    {
        foreach (var rule in _rules)
        {
            if (rule.BaseTypes.Count == 0)
            {
                continue;
            }

            foreach (var baseSymbol in rule.BaseTypes)
            {
                if (rule.IsMatch(type, baseSymbol))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private readonly record struct ReflectionUsageRule(
        ConcurrentSymbolHashSet<INamedTypeSymbol> BaseTypes,
        Func<INamedTypeSymbol, INamedTypeSymbol, bool> Matcher)
    {
        public bool IsMatch(INamedTypeSymbol type, INamedTypeSymbol baseSymbol) => Matcher(type, baseSymbol);
    }
}
