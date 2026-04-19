using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using System.Windows.Threading;
using SolutionHelper.Extensions;

namespace SolutionHelper.Tabs;

public static class AnalyzerState
{
    private static readonly DispatcherTimer _timer;

    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedTypes { get; } = new();

    public static bool AddUsedTypes(INamedTypeSymbol symbol)
    {
        return UsedTypes.Add(symbol);
    }

    public static ConcurrentSymbolHashSet<ISymbol> UsedMembers { get; } = new();

    public static bool AddUsedMembers(ISymbol symbol)
    {
        return UsedMembers.Add(symbol);
    }

    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedAsAssignableFrom { get; } = [];

    public static ConcurrentSymbolHashSet<INamedTypeSymbol> UsedAsSubclassOf { get; } = [];

    private static readonly Dictionary<WorkspaceViewModel, AnalyzerWorkspaceData> _datas = [];

    private static readonly ConcurrentDictionary<ITypeSymbol, ITypeSymbol> _baseTypes = [];

    public static void RegisterBaseType(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        Debug.Assert(type != null);
        Debug.Assert(baseType != null);
        Debug.Assert(type.ToDisplayString() != baseType.ToDisplayString());

        _baseTypes.TryAdd(type, baseType);
    }

    public static ITypeSymbol? GetBaseType(this ITypeSymbol type)
    {
        if (_baseTypes.TryGetValue(type, out var bt))
        {
            return bt;
        }

        return type.BaseType;
    }

    public static IEnumerable<ITypeSymbol> SelfAndBaseTypes(this ITypeSymbol type)
    {
        yield return type;

        foreach (var baseType in BaseTypes(type))
        {
            yield return baseType;
        }
    }

    public static IEnumerable<ITypeSymbol> BaseTypes(this ITypeSymbol type)
    {
        var t = type.GetBaseType();

        for (; t != null; t = t.GetBaseType())
        {
            yield return t;
        }
    }

    public static AnalyzerWorkspaceData GetData(WorkspaceViewModel model)
    {
        if (!_datas.TryGetValue(model, out var data))
        {
            data = new AnalyzerWorkspaceData(model);
            _datas.Add(model, data);
        }

        return data;
    }

    static AnalyzerState()
    {
        _timer =  new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.ApplicationIdle, TimerTick, Dispatcher.CurrentDispatcher);
        _timer.Start();
    }

    static readonly HashSet<IHasTick> _ticks = new();
    
    public static void EnqueueTick(IHasTick hasTick)
    {
        _ticks.Add(hasTick);
    }

    private static void TimerTick(object sender, EventArgs eventArgs)
    {
        var lst = _ticks.ToList();
        _ticks.Clear();
        foreach (var tick in lst)
        {
            tick.Tick();
        }
    }
}

public interface IHasTick
{
    void Tick();
}