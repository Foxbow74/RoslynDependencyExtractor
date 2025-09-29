using Microsoft.CodeAnalysis;
using SolutionHelper.Tabs;

namespace SolutionHelper.Infrastructure;

public static class MemberUsageHelper
{
    public static bool AddMember(this AnalyzerProjectData projectData, ISymbol? symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        return symbol switch
        {
            null => false,
            IMethodSymbol method => projectData.AddMethod(method, allMembers),
            IPropertySymbol property => projectData.AddProperty(property, allMembers),
            IFieldSymbol field => projectData.AddField(field, allMembers),
            _ => false
        };
    }

    public static bool AddField(this AnalyzerProjectData projectData, IFieldSymbol symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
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
            if (projectData.AddField(od, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }

    public static bool AddMethod(this AnalyzerProjectData projectData, IMethodSymbol item, ConcurrentSymbolHashSet<ISymbol> allMembers)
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

            if (symbol.OverriddenMethod is { } om && projectData.AddMethod(om, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.OriginalDefinition is { } od && od != symbol && projectData.AddMethod(od, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.ReducedFrom is { } red && projectData.AddMethod(red, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }

            if (symbol.ConstructedFrom is { } cf && cf != symbol && projectData.AddMethod(cf, allMembers))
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

    public static bool AddProperty(this AnalyzerProjectData projectData, IPropertySymbol item, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        foreach (IPropertySymbol symbol in RoslynExtensions.GetOriginalSymbols(item, projectData.Data))
        {
            if (AnalyzerState.UsedMembers.Contains(symbol))
                return true;

            if (symbol.OverriddenProperty is { } op && projectData.AddProperty(op, allMembers))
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

            if (symbol.OriginalDefinition is { } od && od != symbol && projectData.AddProperty(od, allMembers))
            {
                projectData.Data.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }
}
