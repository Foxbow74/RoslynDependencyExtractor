using Microsoft.CodeAnalysis;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace SolutionHelper.Infrastructure;

/// <summary>
/// Потокобезопасный HashSet для ISymbol, использующий ToDisplayString для сравнения.
/// </summary>
[DebuggerDisplay("Count: {Count()}")]
public class ConcurrentSymbolHashSet<T> : IEnumerable<T> where T:ISymbol
{
    private readonly ConcurrentDictionary<T, byte> _dict = new(NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.Instance);

    /// <summary>
    /// Потокобезопасный HashSet для ISymbol, использующий ToDisplayString для сравнения.
    /// </summary>
    public ConcurrentSymbolHashSet(IEnumerable<T> enumerable)
    {
        foreach (var o in enumerable)
        {
            Add(o);
        }
    }

    public ConcurrentSymbolHashSet()
    {
    }

    public bool Add(T item) => _dict.TryAdd(item, 0);

    public bool Remove(T item) => _dict.TryRemove(item, out _);

    public bool Contains(T item) => _dict.ContainsKey(item);

    public void Clear() => _dict.Clear();

    public int Count => _dict.Count;

    public IEnumerator<T> GetEnumerator() => _dict.Keys.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public IEnumerable<T> Except(ConcurrentSymbolHashSet<T> second)
    {
        return this.Where(e => !second.Contains(e));
    }

    public IEnumerable<T> Intersect(ConcurrentSymbolHashSet<T> second)
    {
        return this.Where(second.Contains);
    }

    ///// <summary>
    ///// Добавляет символ или возвращает существующий.
    ///// </summary>
    //public ISymbol GetOrAdd(ISymbol item)
    //{
    //    _dict.GetOrAdd(item, _ => 0);
    //    return item;
    //}
}


public static class ConcurrentSymbolHashSetHelper
{
    public static ConcurrentSymbolHashSet<T> ToSymbolHashSet<T>(this IEnumerable<T> enumerable) where T : ISymbol
    {
        return new ConcurrentSymbolHashSet<T>(enumerable);
    }
}