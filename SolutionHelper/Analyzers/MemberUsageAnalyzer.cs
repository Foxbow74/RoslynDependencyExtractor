using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class MemberUsageAnalyzer : AbstractAnalyzerEx<Document>
{
    public MemberUsageAnalyzer(bool inOther)
    {
        InOther = inOther;
    }
    
    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.SourceDocuments, 5);
    }

    protected override async Task Process(AnalyzerProjectData projectData, Document[] documents, CancellationToken token)
    {
        foreach (var document in documents)
        {
            if (token.IsCancellationRequested) return;

            var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
            if (root == null) return;

            var semanticModel = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
            if (semanticModel == null) return;

            var invocations = root.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token).Symbol)
                .OfType<IMethodSymbol>();

            foreach (var symbol in invocations)
            {
                if (symbol?.ToDisplayString() == "SolutionHelper.AbstractIndexProperty.this[string]")
                {

                }
                projectData.AddMethod(symbol, projectData.Data.AllMembers);
            }

            var members = root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token).Symbol);

            foreach (var symbol in members)
            {
                projectData.AddMember(symbol, projectData.Data.AllMembers);
            }


            var elementAccesses = root.DescendantNodes()
                .OfType<ElementAccessExpressionSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token).Symbol);

            foreach (var symbol in elementAccesses)
            {
                projectData.AddMember(symbol, projectData.Data.AllMembers);
            }

            var idents = root.DescendantNodes()
                .OfType<IdentifierNameSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token))
                .GroupBy(e => e.Symbol)
                .Select(e => e.First())
                .ToList();

            foreach (var symbolInfo in idents)
            {
                var symbol = symbolInfo.Symbol;
                
                // 2. Если это candidate symbols (method group)
                if (symbol == null && symbolInfo.CandidateSymbols.Length > 0)
                {
                    foreach (var candidate in symbolInfo.CandidateSymbols)
                    {
                        if (candidate is IMethodSymbol candidateMethod)
                        {
                            projectData.AddMethod(candidateMethod, projectData.Data.AllMembers);
                        }
                    }
                }
                else if (symbol is IMethodSymbol methodSymbol)
                {
                    projectData.AddMethod(methodSymbol, projectData.Data.AllMembers);
                }
                else if (symbol != null)
                {
                    projectData.AddMember(symbol, projectData.Data.AllMembers);
                }
            }
        }

        AddProgress(documents.Length, projectData);
    }
}
