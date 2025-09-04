using System.Windows.Threading;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs;

public static class GlobalInfo
{
    public static DispatcherTimer _timer;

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

    static GlobalInfo()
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