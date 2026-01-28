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
            //if (!document.Name.Contains("CommandProvider"))
            //{
            //    continue;
            //}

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
        SemanticModel semanticModel,
        CancellationToken ct = default)
    {
        // method group / member access: commandInterface.IsAssignableFrom
        if (expr is MemberAccessExpressionSyntax ma)
        {
            // typeof(X).IsAssignableFrom
            if (ma.Expression is TypeOfExpressionSyntax toe)
            {
                var t = semanticModel.GetTypeInfo(toe.Type, ct).Type as INamedTypeSymbol;
                if (t is not null) yield return t;
                yield break;
            }

            // commandInterface.IsAssignableFrom  -> идём в объявление commandInterface
            var resolved = TryResolveTypeFromTypeVariable(ma.Expression, semanticModel, ct);
            if (resolved is not null) yield return resolved;

            yield break;
        }

        // invocation: something.IsAssignableFrom(typeof(Y))
        if (expr is InvocationExpressionSyntax inv)
        {
            // левый тип (если typeof(...) или переменная типа Type)
            if (inv.Expression is MemberAccessExpressionSyntax ma2)
            {
                if (ma2.Expression is TypeOfExpressionSyntax toe2)
                {
                    var left = semanticModel.GetTypeInfo(toe2.Type, ct).Type as INamedTypeSymbol;
                    if (left is not null) yield return left;
                }
                else
                {
                    var left = TryResolveTypeFromTypeVariable(ma2.Expression, semanticModel, ct);
                    if (left is not null) yield return left;
                }
            }

            // правые типы typeof(...)
            foreach (var arg in inv.ArgumentList.Arguments)
            {
                if (arg.Expression is TypeOfExpressionSyntax toeArg)
                {
                    var right = semanticModel.GetTypeInfo(toeArg.Type, ct).Type as INamedTypeSymbol;
                    if (right is not null) yield return right;
                }
            }
        }
    }

    private static INamedTypeSymbol? TryResolveTypeFromTypeVariable(
    ExpressionSyntax expr,
    SemanticModel semanticModel,
    CancellationToken ct = default)
    {
        // commandInterface
        if (expr is not IdentifierNameSyntax id)
            return null;

        var symbol = semanticModel.GetSymbolInfo(id, ct).Symbol;

        // local: var commandInterface = ...
        if (symbol is ILocalSymbol local)
            return TryGetNamedTypeFromLocalInitializer(local, ct);

        // field: private readonly Type commandInterface = ...
        if (symbol is IFieldSymbol field)
            return TryGetNamedTypeFromFieldInitializer(field, ct);

        // property: Type CommandInterface { get; } = typeof(...)
        if (symbol is IPropertySymbol prop)
            return TryGetNamedTypeFromPropertyInitializer(prop, ct);

        return null;

        INamedTypeSymbol? TryGetNamedTypeFromTypeOf(ExpressionSyntax initExpr)
        {
            if (initExpr is not TypeOfExpressionSyntax toe)
                return null;

            return semanticModel.GetTypeInfo(toe.Type, ct).Type as INamedTypeSymbol;
        }

        INamedTypeSymbol? TryGetNamedTypeFromLocalInitializer(ILocalSymbol s, CancellationToken ct2)
        {
            foreach (var declRef in s.DeclaringSyntaxReferences)
            {
                var node = declRef.GetSyntax(ct2);

                if (node is VariableDeclaratorSyntax { Initializer.Value: var init })
                    return TryGetNamedTypeFromTypeOf(init);
            }
            return null;
        }

        INamedTypeSymbol? TryGetNamedTypeFromFieldInitializer(IFieldSymbol s, CancellationToken ct2)
        {
            foreach (var declRef in s.DeclaringSyntaxReferences)
            {
                var node = declRef.GetSyntax(ct2);

                if (node is VariableDeclaratorSyntax { Initializer.Value: var init })
                    return TryGetNamedTypeFromTypeOf(init);
            }
            return null;
        }

        INamedTypeSymbol? TryGetNamedTypeFromPropertyInitializer(IPropertySymbol s, CancellationToken ct2)
        {
            foreach (var declRef in s.DeclaringSyntaxReferences)
            {
                var node = declRef.GetSyntax(ct2);

                if (node is PropertyDeclarationSyntax { Initializer.Value: var init })
                    return TryGetNamedTypeFromTypeOf(init);
            }
            return null;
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
