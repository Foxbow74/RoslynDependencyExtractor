using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class AspNetControllerAnalyzer : AbstractAnalyzerEx<INamedTypeSymbol>
{
    public AspNetControllerAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, INamedTypeSymbol[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.AllTypes);
    }

    protected override Task Process(AnalyzerProjectData projectData, INamedTypeSymbol[] items, CancellationToken token)
    {
        foreach (var type in items)
        {
            if (token.IsCancellationRequested) return Task.CompletedTask;

            if (!IsController(type))
                continue;

            foreach (var methodSymbol in type.GetMembers().OfType<IMethodSymbol>())
            {
                if (methodSymbol.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public &&
                    methodSymbol.MethodKind == MethodKind.Ordinary)
                {
                    projectData.AddUsed(methodSymbol);
                }
            }
        }

        AddProgress(items.Length, projectData);
        return Task.CompletedTask;
    }

    private static bool IsController(INamedTypeSymbol type)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            if (t.ToDisplayString() == "Microsoft.AspNetCore.Mvc.ControllerBase")
                return true;
        }

        foreach (var attribute in type.GetAttributes())
        {
            var attrType = attribute.AttributeClass;
            if (attrType?.ToDisplayString() == "Microsoft.AspNetCore.Mvc.ApiControllerAttribute")
                return true;
        }

        return false;
    }
}

