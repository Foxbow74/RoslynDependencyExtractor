using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class AttributeReflectionUsageAnalyzer : AbstractAnalyzerEx<Document>
{
    public AttributeReflectionUsageAnalyzer(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.SourceDocuments, 5);
    }

    protected override async Task Process(AnalyzerProjectData projectData, Document[] documents, CancellationToken token)
    {
        var processed = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var document in documents)
        {
            if (token.IsCancellationRequested) return;

            var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
            if (root == null) continue;

            var semanticModel = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
            if (semanticModel == null) continue;

            var invocations = root.DescendantNodes().OfType<InvocationExpressionSyntax>();

            foreach (var invocation in invocations)
            {
                var methodSymbol = semanticModel.GetSymbolInfo(invocation, token).Symbol as IMethodSymbol;
                if (methodSymbol == null) continue;

                if (methodSymbol.Name is not ("GetCustomAttribute" or "GetCustomAttributes"))
                    continue;

                INamedTypeSymbol? attributeType = null;

                if (methodSymbol.IsGenericMethod && methodSymbol.TypeArguments.Length == 1)
                {
                    attributeType = methodSymbol.TypeArguments[0] as INamedTypeSymbol;
                }
                else if (invocation.ArgumentList.Arguments.Count > 0)
                {
                    var arg = invocation.ArgumentList.Arguments[0];
                    attributeType = semanticModel.GetTypeInfo(arg.Expression, token).Type as INamedTypeSymbol;
                }

                if (attributeType == null || !processed.Add(attributeType)) continue;

                projectData.AddUsed(attributeType);

                foreach (var member in projectData.AllMembers)
                {
                    if (member.GetAttributes().Any(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attributeType)))
                    {
                        projectData.AddUsed(member);
                        if (member.ContainingType is { } ct)
                        {
                            projectData.AddUsed(ct);
                        }
                    }
                }
            }
        }

        AddProgress(documents.Length, projectData);
    }
}
