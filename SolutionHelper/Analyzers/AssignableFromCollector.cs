using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class AssignableFromCollector : AbstractAnalyzer
{
    public AssignableFromCollector(bool inOther)
    {
        InOther = inOther;
    }
    
    public override async Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        foreach (var baseSymbol in await FindTypesUsedInIsAssignableFrom(projectData))
        {
            AnalyzerState.UsedAsAssignableFrom.Add(baseSymbol);
        }
    }

    // Вход: объект Project (Microsoft.CodeAnalysis.Project)
    public async Task<HashSet<INamedTypeSymbol>> FindTypesUsedInIsAssignableFrom(AnalyzerProjectData projectData)
    {
        var result = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var document in projectData.SourceDocuments)
        {
            var syntaxRoot = await document.GetSyntaxRootAsync();
            if (syntaxRoot == null)
                continue;

            var semanticModel = await document.GetSemanticModelAsync();
            if (semanticModel == null)
                continue;

            var invocations = syntaxRoot.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Where(inv => inv.Expression is MemberAccessExpressionSyntax { Name.Identifier.Text: nameof(Type.IsAssignableFrom) });

            foreach (var invocation in invocations)
            {
                // Проверяем аргументы: IsAssignableFrom(typeof(SomeType))
                foreach (var arg in invocation.ArgumentList.Arguments)
                {
                    if (arg.Expression is TypeOfExpressionSyntax typeofExpr)
                    {
                        var typeInfo = semanticModel.GetTypeInfo(typeofExpr.Type);
                        if (typeInfo.Type is INamedTypeSymbol namedType)
                        {
                            result.Add(namedType);
                        }
                    }
                }

                // Проверяем объект вызова: typeof(SomeType).IsAssignableFrom(...)
                if (invocation.Expression is MemberAccessExpressionSyntax memberAccess &&
                    memberAccess.Expression is TypeOfExpressionSyntax typeofExpr2)
                {
                    var typeInfo = semanticModel.GetTypeInfo(typeofExpr2.Type);
                    if (typeInfo.Type is INamedTypeSymbol namedType)
                    {
                        result.Add(namedType);
                    }
                }
            }
        }

        return result;
    }

}