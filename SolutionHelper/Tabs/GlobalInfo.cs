using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public static class GlobalInfo
{
    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedTypes { get; } = new();
    
    public static ConcurrentSymbolHashSet<ISymbol> UsedMembers { get; } = new();

    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedAsAssignableFrom { get; } = new();

    private static Dictionary<WorkspaceViewModel, AnalyzerData> _datas = [];

    public static AnalyzerData GetData(WorkspaceViewModel model)
    {
        if (!_datas.TryGetValue(model, out var data))
        {
            data = new AnalyzerData(model);
            _datas.Add(model, data);
        }

        return data;
    }

    public static AnalyzerData GetData(WorkspaceViewModel model, IEnumerable<AnalyzerData> datas)
    {
        if (!_datas.TryGetValue(model, out var data))
        {
            data = new AnalyzerData(model, datas);
        }

        return data;
    }
}