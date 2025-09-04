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
                AddMethod(projectData, symbol, allMembers);
            }

            var members = root.DescendantNodes()
                .OfType<MemberAccessExpressionSyntax>()
                .Select(inv => semanticModel.GetSymbolInfo(inv, token).Symbol);

            foreach (var symbol in members)
            {
                AddMember(projectData, symbol, allMembers);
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
                            AddMethod(projectData, candidateMethod, allMembers);
                        }
                    }
                }
                else if (symbol is IMethodSymbol methodSymbol)
                {
                    AddMethod(projectData, methodSymbol, allMembers);
                }
                else if(symbol!=null)
                {
                    if (symbol.Name == "ChunkSize")
                    {

                    }

                    AddMember(projectData, symbol, allMembers);

                }
            }
        }

        AddProgress(documents.Length, projectData);
    }

    private void AddMember(AnalyzerProjectData projectData, ISymbol? symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (symbol == null)
        {

        }
        else if (symbol is IMethodSymbol methodSymbol)
        {
            AddMethod(projectData, methodSymbol, allMembers);
        }
        else if (symbol is IPropertySymbol propertySymbol)
        {
            AddProperty(projectData, propertySymbol, allMembers);
        }
        else if (symbol is IFieldSymbol fieldSymbol)
        {
            AddField(projectData, fieldSymbol, allMembers);
        }
    }

    private bool AddField(AnalyzerProjectData projectData, IFieldSymbol symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (GlobalInfo.UsedMembers.Contains(symbol))
        {
            return true;
        }

        if (allMembers.Contains(symbol))
        {
            projectData.AddUsed(symbol);
            return true;
        }

        if (symbol.OriginalDefinition is { } od && od != symbol)
        {
            if (AddField(projectData, od, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }

    private bool AddMethod(AnalyzerProjectData projectData, IMethodSymbol symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (GlobalInfo.UsedMembers.Contains(symbol))
        {
            return true;
        }
        
        if (allMembers.Contains(symbol))
        {
            projectData.AddUsed(symbol);
            return true;
        }

        if (symbol.ExplicitInterfaceImplementations.Any())
        {
            return false;
        }


        if (symbol.OverriddenMethod is { } om)
        {
            if (AddMethod(projectData, om, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        if (symbol.OriginalDefinition is { } od && od!=symbol)
        {
            if (AddMethod(projectData, od, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        if (symbol.ReducedFrom is { } red)
        {
            if (AddMethod(projectData, red, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        if (symbol.ConstructedFrom is { } cf && cf!=symbol)
        {
            if (AddMethod(projectData, cf, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }

    private bool AddProperty(AnalyzerProjectData projectData, IPropertySymbol symbol, ConcurrentSymbolHashSet<ISymbol> allMembers)
    {
        if (GlobalInfo.UsedMembers.Contains(symbol))
        {
            return true;
        }

        if (symbol.OverriddenProperty is {} op)
        {
            if (AddProperty(projectData, op, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        if (symbol.ExplicitInterfaceImplementations.Any())
        {
            return false;
        }

        if (allMembers.Contains(symbol))
        {
            projectData.AddUsed(symbol);
            return true;
        }

        if (symbol.OriginalDefinition is { } od && od!=symbol)
        {
            if (AddProperty(projectData, od, allMembers))
            {
                projectData.AddUsed(symbol);
                return true;
            }
        }

        return false;
    }
}
