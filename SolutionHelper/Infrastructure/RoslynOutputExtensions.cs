using Microsoft.CodeAnalysis;

namespace SolutionHelper.Infrastructure;

public static class RoslynOutputExtensions
{
    public static string ToStr(this ITypeSymbol symbol)
    {
        if (symbol.ToDisplayString().Contains("Generic"))
        {

        }
        if (symbol is INamedTypeSymbol nts)
        {
            if (nts.SpecialType != SpecialType.None) return symbol.Name.ToLower();

            if (nts.IsGenericType)
            {
                var ds = nts.ToDisplayString();
                string name;
                if (ds.StartsWith("System.Threading.Tasks.Task"))
                {
                    name = "Task";
                }
                else if (nts.BaseType is { } sbt && sbt.SpecialType != SpecialType.None && nts.NullableAnnotation!=NullableAnnotation.None)
                {
                    name = nts.ToString();
                }
                else
                {
                    var nameParts = ds.Substring(0, ds.IndexOf('<')).Split('.').ToList();
                    name = string.Join('.', nameParts.Skip(nameParts.Count > 2 ? nameParts.Count - 2 : 0));
                }

                var args = string.Join(", ", nts.TypeArguments.Select(t => t.ToStr()));
                return $"{name}<{args}>";
            }
            else
            {
                if (symbol.ToDisplayString() == "System.Threading.Tasks.Task")
                {
                    return "Task";
                }

                var nameParts = symbol.ToDisplayString().Split('.').ToList();
                var name = string.Join('.', nameParts.Skip(nameParts.Count > 2 ? nameParts.Count - 2 : 0));
                return name;
            }
        }

        return symbol.Name;
    }

    public static string ToStr(this IMethodSymbol symbol)
    {
        var ret = symbol.ReturnType.ToStr();
        var args = string.Join(", ", symbol.Parameters.Select(p => p.Type.ToStr()));
        if (symbol.IsGenericMethod)
        {
            var gargs = string.Join(", ", symbol.TypeParameters.Select(t => t.ToStr()));
            return $"{ret} {symbol.Name}<{gargs}>({args})";
        }
        return $"{ret} {symbol.Name}({args})";
    }

}