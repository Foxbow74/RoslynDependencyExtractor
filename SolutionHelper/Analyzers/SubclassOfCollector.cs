using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class SubclassOfCollector : AbstractAnalyzerEx<Document>
{
    public SubclassOfCollector(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.SourceDocuments);
    }

    protected override async Task Process(AnalyzerProjectData projectData, Document[] documents, CancellationToken token)
    {
        foreach (var baseSymbol in await FindTypesUsedInIsSubclassOf(documents))
        {
            AnalyzerState.UsedAsSubclassOf.Add(baseSymbol);
        }
    }

    public async Task<HashSet<INamedTypeSymbol>> FindTypesUsedInIsSubclassOf(Document[] documents)
    {
        var result = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var document in documents)
        {
            var syntaxRoot = await document.GetSyntaxRootAsync();
            if (syntaxRoot == null)
                continue;

            var semanticModel = await document.GetSemanticModelAsync();
            if (semanticModel == null)
                continue;

            var invocations = syntaxRoot.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Where(inv => inv.Expression is MemberAccessExpressionSyntax { Name.Identifier.Text: nameof(Type.IsSubclassOf) });

            foreach (var invocation in invocations)
            {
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

