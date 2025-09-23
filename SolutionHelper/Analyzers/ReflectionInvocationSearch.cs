using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

internal static class ReflectionInvocationSearch
{
    public static async Task CollectTypesAsync(
        Document[] documents,
        string methodName,
        ConcurrentSymbolHashSet<INamedTypeSymbol> target,
        CancellationToken cancellationToken)
    {
        foreach (var document in documents)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            var syntaxRoot = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (syntaxRoot is null)
            {
                continue;
            }

            var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (semanticModel is null)
            {
                continue;
            }

            foreach (var invocation in syntaxRoot.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                if (!IsTargetInvocation(invocation, methodName))
                {
                    continue;
                }

                AddTypesFromArguments(invocation.ArgumentList, semanticModel, target);
                AddTypeFromMemberAccess(invocation.Expression, semanticModel, target);
            }
        }
    }

    private static bool IsTargetInvocation(InvocationExpressionSyntax invocation, string methodName)
    {
        return invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.Text: var identifier }
               && identifier == methodName;
    }

    private static void AddTypesFromArguments(
        ArgumentListSyntax argumentList,
        SemanticModel semanticModel,
        ConcurrentSymbolHashSet<INamedTypeSymbol> target)
    {
        foreach (var argument in argumentList.Arguments)
        {
            if (argument.Expression is not TypeOfExpressionSyntax typeOfExpression)
            {
                continue;
            }

            var typeInfo = semanticModel.GetTypeInfo(typeOfExpression.Type);
            if (typeInfo.Type is INamedTypeSymbol namedType)
            {
                target.Add(namedType);
            }
        }
    }

    private static void AddTypeFromMemberAccess(
        ExpressionSyntax expression,
        SemanticModel semanticModel,
        ConcurrentSymbolHashSet<INamedTypeSymbol> target)
    {
        if (expression is not MemberAccessExpressionSyntax { Expression: TypeOfExpressionSyntax typeOfExpression })
        {
            return;
        }

        var typeInfo = semanticModel.GetTypeInfo(typeOfExpression.Type);
        if (typeInfo.Type is INamedTypeSymbol namedType)
        {
            target.Add(namedType);
        }
    }
}
