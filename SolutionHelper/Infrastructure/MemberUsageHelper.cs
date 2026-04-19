using Microsoft.CodeAnalysis;
using SolutionHelper.Extensions;
using SolutionHelper.Tabs;

namespace SolutionHelper.Infrastructure;

public static class MemberUsageHelper
{
    public static bool AddUsedMember(this AnalyzerProjectData projectData, ISymbol? symbol, ConcurrentSymbolHashSet<ISymbol> allMembers, bool addContainingType = true)
    {
        return symbol switch
        {
            null => false,
            IMethodSymbol method => projectData.AddUsedMethod(method, allMembers, addContainingType),
            IPropertySymbol property => projectData.AddUsedProperty(property, allMembers, addContainingType),
            IFieldSymbol field => projectData.AddUsedField(field, allMembers, addContainingType),
            _ => false
        };
    }

    private static bool AddUsedField(this AnalyzerProjectData projectData, IFieldSymbol symbol, ConcurrentSymbolHashSet<ISymbol> allMembers, bool addContainingType = true)
    {
        if (AnalyzerState.UsedMembers.Contains(symbol))
            return true;

        if (allMembers.Contains(symbol))
        {
            projectData.Data.AddUsed(symbol, addContainingType);
            return true;
        }

        if (symbol.OriginalDefinition is { } od && od != symbol)
        {
            if (projectData.AddUsedField(od, allMembers, addContainingType))
            {
                projectData.Data.AddUsed(symbol, addContainingType);
                return true;
            }
        }

        return false;
    }

    private static bool AddUsedMethod(this AnalyzerProjectData projectData, IMethodSymbol item, ConcurrentSymbolHashSet<ISymbol> allMembers, bool addContainingType)
    {
        foreach (IMethodSymbol methodSymbol in RoslynExtensions.GetOriginalSymbols(item, projectData.Data))
        {
            if (AnalyzerState.UsedMembers.Contains(methodSymbol))
            {
                if (addContainingType && !projectData.Data.UsedTypes.Contains(methodSymbol.ContainingType))
                {
                    projectData.Data.AddUsed(methodSymbol.ContainingType);
                }
                return true;
            }

            if (methodSymbol.ExplicitInterfaceImplementations.Any())
                return false;

            if (allMembers.Contains(methodSymbol))
            {
                projectData.Data.AddUsed(methodSymbol, addContainingType);
                return true;
            }

            if (methodSymbol.OverriddenMethod is { } om && projectData.AddUsedMethod(om, allMembers, addContainingType))
            {
                projectData.Data.AddUsed(methodSymbol, addContainingType);
                return true;
            }

            if (methodSymbol.OriginalDefinition is { } od && od != methodSymbol && projectData.AddUsedMethod(od, allMembers, addContainingType))
            {
                projectData.Data.AddUsed(methodSymbol, addContainingType);
                return true;
            }

            if (methodSymbol.ReducedFrom is { } red && projectData.AddUsedMethod(red, allMembers, addContainingType))
            {
                projectData.Data.AddUsed(methodSymbol, addContainingType);
                return true;
            }

            if (methodSymbol.ConstructedFrom is { } cf && cf != methodSymbol && projectData.AddUsedMethod(cf, allMembers, addContainingType))
            {
                projectData.Data.AddUsed(methodSymbol, addContainingType);
                return true;
            }

            if (AnalyzerState.AddUsedMembers(methodSymbol))
            {
                return true;
            }
        }
        
        return false;
    }

    private static bool AddUsedProperty(this AnalyzerProjectData projectData, IPropertySymbol item, ConcurrentSymbolHashSet<ISymbol> allMembers, bool addContainingType = true)
    {
        foreach (IPropertySymbol symbol in RoslynExtensions.GetOriginalSymbols(item, projectData.Data))
        {
            if (AnalyzerState.UsedMembers.Contains(symbol))
                return true;

            if (symbol.OverriddenProperty is { } op && projectData.AddUsedProperty(op, allMembers))
            {
                projectData.Data.AddUsed(symbol, addContainingType);
                return true;
            }

            if (symbol.ExplicitInterfaceImplementations.Any())
                return false;

            if (allMembers.Contains(symbol))
            {
                projectData.Data.AddUsed(symbol, addContainingType);
                return true;
            }

            if (symbol.OriginalDefinition is { } od && od != symbol && projectData.AddUsedProperty(od, allMembers))
            {
                projectData.Data.AddUsed(symbol, addContainingType);
                return true;
            }
        }

        return false;
    }
}
