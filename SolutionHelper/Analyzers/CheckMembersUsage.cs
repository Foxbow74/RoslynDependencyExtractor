using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;


namespace SolutionHelper.Analyzers;

public class CheckMembersUsage : AbstractAnalyzerEx<Document>
{
    public CheckMembersUsage(bool inOther)
    {
        InOther = inOther;
    }
    
    protected override IEnumerable<(AnalyzerProjectData, Document[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        foreach (var tuple in projectDatas.SelectMany(data => data.SourceDocuments.Chunk(ChunkSize).Select(c=>(data,c))))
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
                AddMethod(symbol, allMembers);
            }

            var members = root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token).Symbol);

            foreach (var symbol in members)
            {
                AddMember(symbol, allMembers);
            }

            var idents = root.DescendantNodes()
                .OfType<IdentifierNameSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token));

            foreach (var symbolInfo in idents)
            {
                var symbol = symbolInfo.Symbol;

                if (symbol is IMethodSymbol methodSymbol)
                {
                    AddMethod(methodSymbol, allMembers);
                }
                // 2. Если это candidate symbols (method group)
                else if (symbol == null && symbolInfo.CandidateSymbols.Length > 0)
                {
                    foreach (var candidate in symbolInfo.CandidateSymbols)
                    {
                        if (candidate is IMethodSymbol candidateMethod)
                        {
                            AddMethod(candidateMethod, allMembers);
                        }
                    }
                }
                else
                {
                    AddMember(symbol, allMembers);

                }
            }
        }

        AddProgress(documents.Length, projectData);
    }

    private void AddMember(ISymbol? symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (symbol == null)
        {

        }
        else if (symbol is IMethodSymbol methodSymbol)
        {
            AddMethod(methodSymbol, allMembers);
        }
        else if (symbol is IPropertySymbol propertySymbol)
        {
            AddProperty(propertySymbol, allMembers);
        }
        else if (symbol is IFieldSymbol fieldSymbol)
        {
            if (allMembers.Contains(fieldSymbol))
            {
                GlobalInfo.UsedMembers.Add(fieldSymbol);
            }
        }
    }

    private bool AddMethod(IMethodSymbol methodSymbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (GlobalInfo.UsedMembers.Contains(methodSymbol))
        {
            return true;
        }
        
        if (allMembers.Contains(methodSymbol))
        {
            GlobalInfo.UsedMembers.Add(methodSymbol);
            return true;
        }

        if (methodSymbol.ExplicitInterfaceImplementations.Any())
        {
            return false;
        }


        if (methodSymbol.OverriddenMethod is { } om)
        {
            if (AddMethod(om, allMembers))
            {
                GlobalInfo.UsedMembers.Add(methodSymbol);
                return true;
            }
        }

        if (methodSymbol.OriginalDefinition is { } od && od!=methodSymbol)
        {
            if (AddMethod(od, allMembers))
            {
                GlobalInfo.UsedMembers.Add(methodSymbol);
                return true;
            }
        }

        if (methodSymbol.ReducedFrom is { } red)
        {
            if (AddMethod(red, allMembers))
            {
                GlobalInfo.UsedMembers.Add(methodSymbol);
                return true;
            }
        }

        if (methodSymbol.ConstructedFrom is { } cf && cf!=methodSymbol)
        {
            if (AddMethod(cf, allMembers))
            {
                GlobalInfo.UsedMembers.Add(methodSymbol);
                return true;
            }
        }

        return false;
    }

    private bool AddProperty(IPropertySymbol propertySymbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (GlobalInfo.UsedMembers.Contains(propertySymbol))
        {
            return true;
        }

        if (propertySymbol.OverriddenProperty is {} op)
        {
            if (AddProperty(op, allMembers))
            {
                GlobalInfo.UsedMembers.Add(propertySymbol);
                return true;
            }
        }

        if (propertySymbol.ExplicitInterfaceImplementations.Any())
        {
            return false;
        }

        if (allMembers.Contains(propertySymbol))
        {
            GlobalInfo.UsedMembers.Add(propertySymbol);
            return true;
        }

        if (propertySymbol.OriginalDefinition is { } od && od!=propertySymbol)
        {
            if (AddProperty(od, allMembers))
            {
                GlobalInfo.UsedMembers.Add(propertySymbol);
                return true;
            }
        }

        return false;
    }
}
