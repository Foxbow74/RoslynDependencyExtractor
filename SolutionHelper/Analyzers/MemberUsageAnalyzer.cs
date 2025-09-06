using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;


namespace SolutionHelper.Analyzers;

public class MemberUsageAnalyzer : AbstractAnalyzerEx<Document>
{
    public MemberUsageAnalyzer(bool inOther)
    {
        InOther = inOther;
    }
    
    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        foreach (var tuple in projectDatas.SelectMany(data => data.SourceDocuments.Chunk(5).Select(c=>(data,c))))
        {
            yield return tuple;
        }
    }

    protected override async Task Process(AnalyzerProjectData projectData, Document[] documents, CancellationToken token)
    {
        var allMembers = projectData.Data.AllMembers;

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
                projectData.AddMethod(symbol, allMembers);
            }

            var members = root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token).Symbol);

            foreach (var symbol in members)
            {
                projectData.AddMember(symbol, allMembers);
            }

            var idents = root.DescendantNodes()
                .OfType<IdentifierNameSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token))
                .GroupBy(e=>e.Symbol)
                .Select(e=>e.First())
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
                        projectData.AddMethod(candidateMethod, allMembers);
                    }
                    }
                }
                else if (symbol is IMethodSymbol methodSymbol)
                {
                    projectData.AddMethod(methodSymbol, allMembers);
                }
                else if(symbol!=null)
                {
                    if (symbol.Name == "ChunkSize")
                    {

                    }

                    projectData.AddMember(symbol, allMembers);

                }
            }
        }

        AddProgress(documents.Length, projectData);
    }
}
