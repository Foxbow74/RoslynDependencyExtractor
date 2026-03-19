using Microsoft.CodeAnalysis;
using SolutionHelper.Extensions;
using SolutionHelper.Tabs;

namespace SolutionHelper.Infrastructure;

public static class MemberUsageHelper
{
    public static bool AddUsedMember(this AnalyzerProjectData projectData, ISymbol? symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        return symbol switch
        {
            null => false,
            IMethodSymbol method => projectData.AddUsedMethod(method, allMembers),
            IPropertySymbol property => projectData.AddUsedProperty(property, allMembers),
            IFieldSymbol field => projectData.AddUsedField(field, allMembers),
            _ => false
        };
    }

    public static bool AddUsedField(this AnalyzerProjectData projectData, IFieldSymbol symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (AnalyzerState.UsedMembers.Contains(symbol))
            return true;

        if (allMembers.Contains(symbol))
        {
            projectData.Data.AddUsed(symbol);
            return true;
        }

        if (symbol.OriginalDefinition is { } od && od != symbol)
        {
            if (projectData.AddUsedField(od, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }

    public static bool AddUsedMethod(this AnalyzerProjectData projectData, IMethodSymbol item, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        foreach (IMethodSymbol symbol in RoslynExtensions.GetOriginalSymbols(item, projectData.Data))
        {
            if (AnalyzerState.UsedMembers.Contains(symbol))
                return true;

            if (symbol.ExplicitInterfaceImplementations.Any())
                return false;

            if (allMembers.Contains(symbol))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.OverriddenMethod is { } om && projectData.AddUsedMethod(om, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.OriginalDefinition is { } od && od != symbol && projectData.AddUsedMethod(od, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.ReducedFrom is { } red && projectData.AddUsedMethod(red, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.ConstructedFrom is { } cf && cf != symbol && projectData.AddUsedMethod(cf, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (AnalyzerState.UsedMembers.Add(symbol))
            {
                return true;
            }
        }
        
        return false;
    }

    public static bool AddUsedProperty(this AnalyzerProjectData projectData, IPropertySymbol item, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        foreach (IPropertySymbol symbol in RoslynExtensions.GetOriginalSymbols(item, projectData.Data))
        {
            if (AnalyzerState.UsedMembers.Contains(symbol))
                return true;

            if (symbol.OverriddenProperty is { } op && projectData.AddUsedProperty(op, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.ExplicitInterfaceImplementations.Any())
                return false;

            if (allMembers.Contains(symbol))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.OriginalDefinition is { } od && od != symbol && projectData.AddUsedProperty(od, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }
}
