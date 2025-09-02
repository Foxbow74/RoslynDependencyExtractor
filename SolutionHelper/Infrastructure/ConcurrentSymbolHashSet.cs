using System.Collections;
using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;

namespace SolutionHelper.Infrastructure;

/// <summary>
/// Потокобезопасный HashSet для ISymbol, использующий ToDisplayString для сравнения.
/// </summary>
public class ConcurrentSymbolHashSet<T> : IEnumerable<T> where T:ISymbol
{
    private readonly ConcurrentDictionary<T, byte> _dict = new(NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.Instance);

    public bool Add(T item) => _dict.TryAdd(item, 0);

    public bool Remove(T item) => _dict.TryRemove(item, out _);

    public bool Contains(T item) => _dict.ContainsKey(item);

    public void Clear() => _dict.Clear();

    public int Count => _dict.Count;

    public IEnumerator<T> GetEnumerator() => _dict.Keys.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    ///// <summary>
    ///// Добавляет символ или возвращает существующий.
    ///// </summary>
    //public ISymbol GetOrAdd(ISymbol item)
    //{
    //    _dict.GetOrAdd(item, _ => 0);
    //    return item;
    //}
}