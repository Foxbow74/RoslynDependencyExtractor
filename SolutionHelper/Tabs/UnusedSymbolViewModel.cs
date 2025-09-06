using Microsoft.CodeAnalysis;

namespace SolutionHelper.Tabs;

public class UnusedSymbolViewModel(ISymbol symbol, string add)
{
    public string Symbol { get; } = symbol.ToDisplayString();

    public string Add { get; } = add;
    
    public SymbolKind Kind { get; } = symbol.Kind;
}