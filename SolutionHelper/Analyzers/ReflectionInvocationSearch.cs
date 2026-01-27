using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

internal static class ReflectionInvocationSearch
{
    public static async Task CollectTypesAsync(Document[] documents,
        string methodName,
        ConcurrentSymbolHashSet<INamedTypeSymbol> target,
        CancellationToken cancellationToken, AnalyzerProjectData projectData)
    {
        foreach (var document in documents)
        {
            if (document.Name.Contains("CommandProvider"))
            {

            }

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

            List<INamedTypeSymbol> types = [];

            foreach (var node in syntaxRoot.DescendantNodes())
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                if (node is InvocationExpressionSyntax inv)
                {
                    if (TryGetTargetMethod(inv, semanticModel, methodName, out _))
                    {
                        foreach (var t in ExtractTypesFromUse(inv, semanticModel))
                        {
                            types.Add(t);
                        }
                    }
                }
                else if (node is MemberAccessExpressionSyntax ma)
                {
                    if (TryGetTargetMethod(ma, semanticModel, methodName, out _))
                    {
                        foreach (var t in ExtractTypesFromUse(ma, semanticModel))
                        {
                            types.Add(t);
                        }
                    }
                }

                foreach (var namedTypeSymbol in types)
                {
                    target.Add(namedTypeSymbol);
                }
            }
        }
    }
    
    private static IEnumerable<INamedTypeSymbol> ExtractTypesFromUse(
        ExpressionSyntax expr,
        SemanticModel semanticModel)
    {
        // case: typeof(X).IsAssignableFrom  (method-group)
        if (expr is MemberAccessExpressionSyntax { Expression: TypeOfExpressionSyntax toe })
        {
            var t = semanticModel.GetTypeInfo(toe.Type).Type as INamedTypeSymbol;
            if (t is not null) yield return t;
            yield break;
        }

        // case: typeof(X).IsAssignableFrom(typeof(Y)) (invocation)
        if (expr is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Expression: TypeOfExpressionSyntax toe2 },
                ArgumentList: { } args
            })
        {
            var left = semanticModel.GetTypeInfo(toe2.Type).Type as INamedTypeSymbol;
            if (left is not null) yield return left;

            foreach (var a in args.Arguments)
            {
                if (a.Expression is TypeOfExpressionSyntax toeArg)
                {
                    var right = semanticModel.GetTypeInfo(toeArg.Type).Type as INamedTypeSymbol;
                    if (right is not null) yield return right;
                }
            }
        }
    }

    private static bool TryGetTargetMethod(
        ExpressionSyntax expr,
        SemanticModel semanticModel,
        string methodName,
        out IMethodSymbol? method)
    {
        method = null;

        // 1) Вызов: something.IsAssignableFrom(...)
        if (expr is InvocationExpressionSyntax inv)
            expr = inv.Expression;

        // 2) И вызов, и method group выглядят как MemberAccess: <left>.<name>
        if (expr is not MemberAccessExpressionSyntax ma)
            return false;

        if (ma.Name.Identifier.ValueText != methodName)
            return false;

        var symbol = semanticModel.GetSymbolInfo(ma).Symbol;

        // Иногда SymbolInfo.Symbol null, но есть CandidateSymbols
        if (symbol is null && semanticModel.GetSymbolInfo(ma).CandidateSymbols.Length > 0)
            symbol = semanticModel.GetSymbolInfo(ma).CandidateSymbols[0];

        if (symbol is not IMethodSymbol ms)
            return false;

        // Опционально (но полезно): отфильтровать именно System.Type.IsAssignableFrom(Type)
        if (ms.ContainingType?.ToDisplayString() != "System.Type")
            return false;

        method = ms;
        return true;
    }
}
