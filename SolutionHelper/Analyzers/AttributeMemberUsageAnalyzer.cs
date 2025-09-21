using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class AttributeMemberUsageAnalyzer : AbstractAnalyzerEx<Document>
{
    public override string Name => "Attribute Member Usage";

    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.SourceDocuments, 5);
    }

    protected override async Task Process(AnalyzerProjectData projectData, Document[] documents, CancellationToken token)
    {
        foreach (var document in documents)
        {
            if (token.IsCancellationRequested)
                return;

            var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
            if (root == null)
                continue;

            var semanticModel = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
            if (semanticModel == null)
                continue;

            foreach (var attribute in root.DescendantNodes().OfType<AttributeSyntax>())
            {
                if (token.IsCancellationRequested)
                    return;

                var argumentList = attribute.ArgumentList;
                if (argumentList == null)
                    continue;

                foreach (var argument in argumentList.Arguments)
                {
                    var expression = argument.Expression;
                    if (expression == null)
                        continue;

                    ProcessExpression(projectData, semanticModel, expression, token);
                }
            }
        }

        AddProgress(documents.Length, projectData);
    }

    private static void ProcessExpression(AnalyzerProjectData projectData, SemanticModel semanticModel, ExpressionSyntax expression, CancellationToken token)
    {
        foreach (var identifier in expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
        {
            if (token.IsCancellationRequested)
                return;

            var symbolInfo = semanticModel.GetSymbolInfo(identifier, token);
            if (TryAddSymbol(projectData, symbolInfo.Symbol))
                continue;

            if (symbolInfo.CandidateSymbols.Length == 0)
                continue;

            foreach (var candidate in symbolInfo.CandidateSymbols)
            {
                TryAddSymbol(projectData, candidate);
            }
        }

        foreach (var memberAccess in expression.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
        {
            if (token.IsCancellationRequested)
                return;

            var symbol = semanticModel.GetSymbolInfo(memberAccess, token).Symbol;
            TryAddSymbol(projectData, symbol);
        }
    }

    private static bool TryAddSymbol(AnalyzerProjectData projectData, ISymbol? symbol)
    {
        return projectData.AddMember(symbol, projectData.Data.AllMembers);
    }
}
