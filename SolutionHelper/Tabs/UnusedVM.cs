using Microsoft.CodeAnalysis;

namespace SolutionHelper.Tabs;

public class UnusedVM(ISymbol symbol, string add)
{
    public string Symbol { get; } = symbol.ToDisplayString();

    public string Add { get; } = add;
    
    public SymbolKind Kind { get; } = symbol.Kind;
}