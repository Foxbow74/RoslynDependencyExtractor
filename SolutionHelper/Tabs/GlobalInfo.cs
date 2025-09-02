using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public static class GlobalInfo
{
    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedTypes { get; } = new();
    
    public static ConcurrentSymbolHashSet<ISymbol> UsedMembers { get; } = new();

    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedAsAssignableFrom { get; } = new();

    private static readonly Dictionary<WorkspaceViewModel, AnalyzerWorkspaceData> _datas = [];

    public static AnalyzerWorkspaceData GetData(WorkspaceViewModel model)
    {
        if (!_datas.TryGetValue(model, out var data))
        {
            data = new AnalyzerWorkspaceData(model);
            _datas.Add(model, data);
        }

        return data;
    }
}