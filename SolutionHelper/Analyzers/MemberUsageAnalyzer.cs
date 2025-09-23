using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

public class MemberUsageAnalyzer : AbstractAnalyzerEx<Document>
{
    public override string Name => "Member Usage";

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

            var walker = new MemberUsageWalker(projectData, semanticModel, token);
            walker.Visit(root);
        }

        AddProgress(documents.Length, projectData);
    }

    private sealed class MemberUsageWalker : CSharpSyntaxWalker
    {
        private readonly AnalyzerProjectData _projectData;
        private readonly SemanticModel _semanticModel;
        private readonly CancellationToken _token;

        public MemberUsageWalker(AnalyzerProjectData projectData, SemanticModel semanticModel, CancellationToken token)
        {
            _projectData = projectData;
            _semanticModel = semanticModel;
            _token = token;
        }

        public override void Visit(SyntaxNode? node)
        {
            if (node == null || _token.IsCancellationRequested)
                return;

            base.Visit(node);
        }

        public override void VisitInvocationExpression(InvocationExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
                return;

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token));

            base.VisitInvocationExpression(node);
        }

        public override void VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
                return;

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token));

            base.VisitMemberAccessExpression(node);
        }

        public override void VisitMemberBindingExpression(MemberBindingExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
                return;

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token));

            base.VisitMemberBindingExpression(node);
        }

        public override void VisitElementAccessExpression(ElementAccessExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
                return;

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token));

            base.VisitElementAccessExpression(node);
        }

        public override void VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (_token.IsCancellationRequested)
                return;

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token));

            base.VisitIdentifierName(node);
        }

        private void AddSymbolInfo(SymbolInfo symbolInfo)
        {
            if (TryAddSymbol(symbolInfo.Symbol))
                return;

            if (symbolInfo.CandidateSymbols.Length == 0)
                return;

            foreach (var candidate in symbolInfo.CandidateSymbols)
            {
                TryAddSymbol(candidate);
            }
        }

        private bool TryAddSymbol(ISymbol? symbol)
        {
            return _projectData.AddMember(symbol, _projectData.Data.AllMembers);
        }
    }
}
