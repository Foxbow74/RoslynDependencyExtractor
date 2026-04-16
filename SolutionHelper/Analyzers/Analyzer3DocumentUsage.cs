using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

/// <summary>
/// Îáõîäèò èñõîäíûå C#-äîêóìåíòû ïðîåêòà, èçâëåêàåò èç íèõ èñïîëüçîâàíèÿ òèïîâ,
/// âûçîâîâ, êîíñòðóêòîðîâ, àòðèáóòîâ è äðóãèõ ñèìâîëîâ è äîáàâëÿåò íàéäåííûå çàâèñèìîñòè
/// â îáùåå ñîñòîÿíèå àíàëèçà.
/// </summary>
public class Analyzer3DocumentUsage : AbstractAnalyzerEx<Document>
{
    public override string Name => "Source code analyze";

    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.SourceDocuments, 5);
    }

    protected override async Task Process(AnalyzerProjectData projectData, Document[] documents, CancellationToken token)
    {
        foreach (var document in documents)
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false);
            if (root is null)
            {
                continue;
            }

            var semanticModel = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
            if (semanticModel is null)
            {
                continue;
            }

            var walker = new DocumentUsageWalker(projectData, semanticModel, token);
            walker.Visit(root);
        }
    }

    private sealed class DocumentUsageWalker : CSharpSyntaxWalker
    {
        private readonly AnalyzerProjectData _projectData;
        private readonly SemanticModel _semanticModel;
        private readonly CancellationToken _token;

        public DocumentUsageWalker(AnalyzerProjectData projectData, SemanticModel semanticModel, CancellationToken token)
        {
            _projectData = projectData;
            _semanticModel = semanticModel;
            _token = token;
        }

        public override void Visit(SyntaxNode? node)
        {
            if (node is null || _token.IsCancellationRequested)
            {
                return;
            }

            if (node is TypeSyntax typeSyntax)
            {
                ProcessTypeSyntax(typeSyntax);
            }
            //else if (node is CompilationUnitSyntax)
            //{

            //}
            //else if (node is UsingDirectiveSyntax)
            //{

            //}
            //else if (node is FileScopedNamespaceDeclarationSyntax)
            //{

            //}
            //else if (node is TypeDeclarationSyntax)
            //{

            //}
            //else if (node is EnumDeclarationSyntax)
            //{

            //}
            //else if (node is EnumMemberDeclarationSyntax)
            //{
            //    var rr = _semanticModel.GetSymbolInfo(node, _token);
            //}
            //else if (node is VariableDeclarationSyntax vds)
            //{
            //    var rr = vds.Type;

            //}
            //else
            //{
            //  var  rrr = _semanticModel.GetSymbolInfo(node, _token);
            //}
            
            base.Visit(node);
        }

        public override void VisitInvocationExpression(InvocationExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitInvocationExpression(node);
        }

        public override void VisitObjectCreationExpression(ObjectCreationExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);
            var typeInfo = _semanticModel.GetTypeInfo(node, _token);
            AddTypeSymbol(typeInfo.Type);
            AddTypeSymbol(typeInfo.ConvertedType);

            base.VisitObjectCreationExpression(node);
        }

        public override void VisitImplicitObjectCreationExpression(ImplicitObjectCreationExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);
            var typeInfo = _semanticModel.GetTypeInfo(node, _token);
            AddTypeSymbol(typeInfo.Type);
            AddTypeSymbol(typeInfo.ConvertedType);

            base.VisitImplicitObjectCreationExpression(node);
        }

        public override void VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitMemberAccessExpression(node);
        }

        public override void VisitMemberBindingExpression(MemberBindingExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitMemberBindingExpression(node);
        }

        public override void VisitElementAccessExpression(ElementAccessExpressionSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitElementAccessExpression(node);
        }

        public override void VisitIdentifierName(IdentifierNameSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            if (!ShouldAnalyzeSimpleName(node))
            {
                base.VisitIdentifierName(node);
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitIdentifierName(node);
        }

        public override void VisitGenericName(GenericNameSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            if (!ShouldAnalyzeSimpleName(node))
            {
                base.VisitGenericName(node);
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitGenericName(node);
        }

        public override void VisitConstructorInitializer(ConstructorInitializerSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitConstructorInitializer(node);
        }

        public override void VisitAttribute(AttributeSyntax node)
        {
            if (_token.IsCancellationRequested)
            {
                return;
            }

            AddSymbolInfo(_semanticModel.GetSymbolInfo(node, _token), node);

            base.VisitAttribute(node);
        }

        private void ProcessTypeSyntax(TypeSyntax node)
        {
            var typeInfo = _semanticModel.GetTypeInfo(node, _token);
            AddTypeSymbol(typeInfo.Type);
            AddTypeSymbol(typeInfo.ConvertedType);
        }

        private static bool ShouldAnalyzeSimpleName(SimpleNameSyntax node)
        {
            return node.Parent switch
            {
                TypeSyntax => false,
                NameMemberCrefSyntax => false,
                MemberAccessExpressionSyntax => false,
                MemberBindingExpressionSyntax => false,
                InvocationExpressionSyntax => false,
                ObjectCreationExpressionSyntax => false,
                ImplicitObjectCreationExpressionSyntax => false,
                AttributeSyntax => false,
                ConstructorInitializerSyntax => false,
                _ => true
            };
        }

        private void AddSymbolInfo(SymbolInfo symbolInfo, SyntaxNode originNode)
        {
            if (TryAddSymbol(symbolInfo.Symbol, originNode))
            {
                return;
            }

            foreach (var candidate in symbolInfo.CandidateSymbols)
            {
                if (TryAddSymbol(candidate, originNode))
                {
                    return;
                }
            }
        }

        private bool TryAddSymbol(ISymbol? symbol, SyntaxNode originNode)
        {
            if (symbol is not null && IsSelfReference(symbol, originNode))
            {
                return false;
            }

            switch (symbol)
            {
                case null:
                    return false;
                case ITypeSymbol typeSymbol:
                    return AddTypeSymbol(typeSymbol);
            }

            if (_projectData.AddUsedMember(symbol, _projectData.Data.AllMembers))
            {
                return true;
            }

            if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
            {
                if (AddTypeSymbol(constructor.ContainingType))
                {
                    return true;
                }
            }

            return AddTypeSymbol(symbol.ContainingType);
        }


        private bool IsSelfReference(ISymbol referencedSymbol, SyntaxNode originNode)
        {
            var enclosing = _semanticModel.GetEnclosingSymbol(originNode.SpanStart, _token);
            if (enclosing is null)
            {
                return false;
            }

            var enclosingComparable = GetComparableSymbol(enclosing);
            var referencedComparable = GetComparableSymbol(referencedSymbol);
            return SymbolEqualityComparer.Default.Equals(enclosingComparable, referencedComparable);
        }

        private static ISymbol GetComparableSymbol(ISymbol symbol)
        {
            if (symbol is IMethodSymbol { AssociatedSymbol: { } associated })
            {
                return associated.OriginalDefinition;
            }

            return symbol.OriginalDefinition;
        }
        private bool AddTypeSymbol(ITypeSymbol? typeSymbol)
        {
            switch (typeSymbol)
            {
                case null:
                    return false;
                case IArrayTypeSymbol arrayType:
                    return AddTypeSymbol(arrayType.ElementType);
                case IPointerTypeSymbol pointerType:
                    return AddTypeSymbol(pointerType.PointedAtType);
                case INamedTypeSymbol { SpecialType: SpecialType.System_Void }:
                    return false;
                case INamedTypeSymbol namedType:
                    return AddNamedType(namedType);
                default:
                    return false;
            }
        }

        private bool AddNamedType(INamedTypeSymbol namedType)
        {
            if (namedType.TypeKind == TypeKind.Error || namedType.TypeKind == TypeKind.TypeParameter)
            {
                return false;
            }

            _projectData.Data.AddUsed(namedType);

            if (!SymbolEqualityComparer.Default.Equals(namedType, namedType.OriginalDefinition))
            {
                _projectData.Data.AddUsed(namedType.OriginalDefinition);
            }

            foreach (var typeArgument in namedType.TypeArguments)
            {
                AddTypeSymbol(typeArgument);
            }

            return true;
        }
    }
}
