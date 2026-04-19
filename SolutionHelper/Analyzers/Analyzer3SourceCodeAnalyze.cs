using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Newtonsoft.Json.Linq;
using SolutionHelper.Extensions;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Analyzers;

/// <summary>
/// Обходит исходные C#-документы проекта, извлекает из них использования типов,
/// вызовов, конструкторов, атрибутов и других символов и добавляет найденные зависимости
/// в общее состояние анализа.
/// </summary>
public class Analyzer3SourceCodeAnalyze : AbstractAnalyzerEx<Document>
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

            var visitor = new DocumentUsageVisitor(projectData, semanticModel, token);
            visitor.Visit(root);
        }
    }

    private sealed class DocumentUsageVisitor : CSharpSyntaxWalker
    {
        private readonly AnalyzerProjectData _projectData;
        private readonly SemanticModel _semanticModel;
        private readonly CancellationToken _token;

        public DocumentUsageVisitor(AnalyzerProjectData projectData, SemanticModel semanticModel, CancellationToken token)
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
            AddTypeSymbol(typeInfo.Type, node);
            AddTypeSymbol(typeInfo.ConvertedType, node);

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
            AddTypeSymbol(typeInfo.Type, node);
            AddTypeSymbol(typeInfo.ConvertedType, node);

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

            SymbolInfo symbolInfo = _semanticModel.GetSymbolInfo(node, _token);

            if (symbolInfo.Symbol==null || _semanticModel.IsSelfReference(symbolInfo.Symbol, node, _token))
            {
                return;
            }

            AddSymbolInfo(symbolInfo, node);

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
            var symbolInfo = _semanticModel.GetSymbolInfo(node, _token);
            var symbol = symbolInfo.Symbol;
            if (symbol != null)
            {
                TryAddSymbol(symbol, node);
            }

            var typeInfo = _semanticModel.GetTypeInfo(node, _token);

            var type = typeInfo.Type;
            if (type is not null && !_semanticModel.IsSelfReference(type, node, _token))
            {
                AddTypeSymbol(type, node);
            }

            var converted = typeInfo.ConvertedType;
            if (converted is not null && !_semanticModel.IsSelfReference(converted, node, _token))
            {
                AddTypeSymbol(converted, node);
            }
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
            if (symbol == null) return false;

            if (symbol is ITypeSymbol typeSymbol) return AddTypeSymbol(typeSymbol, originNode);


            var selfReference = _semanticModel.IsSelfReferenceEx(symbol, originNode, _token);

            if (_projectData.AddUsedMember(symbol, _projectData.Data.AllMembers, !selfReference))
            {
                return true;
            }

            if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } constructor)
            {
                if (AddTypeSymbol(constructor.ContainingType, originNode))
                {
                    return true;
                }
            }

            if (_semanticModel.IsSelfReference(symbol, originNode, _token))
            {
                return false;
            }

            return AddTypeSymbol(symbol.ContainingType, originNode);
        }

        private bool AddTypeSymbol(ITypeSymbol? typeSymbol, SyntaxNode node)
        {
            switch (typeSymbol)
            {
                case null:
                    return false;
                case IArrayTypeSymbol arrayType:
                    return AddTypeSymbol(arrayType.ElementType, node);
                case IPointerTypeSymbol pointerType:
                    return AddTypeSymbol(pointerType.PointedAtType, node);
                case INamedTypeSymbol { SpecialType: SpecialType.System_Void }:
                    return false;
                case INamedTypeSymbol namedType:
                    return AddNamedType(namedType, node);
                default:
                    return false;
            }
        }

        private bool AddNamedType(INamedTypeSymbol namedType, SyntaxNode node)
        {
            if (namedType.TypeKind == TypeKind.Error || namedType.TypeKind == TypeKind.TypeParameter)
            {
                return false;
            }
            
            foreach (var typeArgument in namedType.TypeArguments)
            {
                AddTypeSymbol(typeArgument, node);
            }

            if (_semanticModel.IsSelfReferenceEx(namedType, node, _token))
            {
                return false;
            }

            _projectData.Data.AddUsed(namedType);

            return true;
        }
    }
}
