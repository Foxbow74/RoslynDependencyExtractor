using Microsoft.CodeAnalysis;

namespace SolutionHelper.Infrastructure;

public class NamedTypeSymbolDisplayStringComparer : IEqualityComparer<INamedTypeSymbol>
{
    public bool Equals(INamedTypeSymbol? x, INamedTypeSymbol? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        return x.ToDisplayString() == y.ToDisplayString();
    }

    public int GetHashCode(INamedTypeSymbol obj)
    {
        return obj.ToDisplayString().GetHashCode();
    }

    public class NestedDummySampleClass
    {
    }

    public class SymbolStringComparer<T> : IEqualityComparer<T> where T:ISymbol
    {
        public static readonly SymbolStringComparer<T> InstanceSample = new();

        public static readonly SymbolStringComparer<T> Instance = new();

        public void NestedFake() { }

        public bool Equals(T? x, T? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null) return false;
            if (x.Kind!=y.Kind) return false;
            return x.ToDisplayString() == y.ToDisplayString();
        }

        public int GetHashCode(T obj)
        {
            return obj.ToDisplayString().GetHashCode();
        }
    }
}
