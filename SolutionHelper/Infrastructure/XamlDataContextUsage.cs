using Microsoft.CodeAnalysis;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SolutionHelper.Infrastructure;

public static class XamlDataContextUsage
{
    // ===== Regex (Unicode-friendly) =====

    // {Binding Path=Имя.Свойства}  -> группа p
    private static readonly Regex RxBindingPathNamed =
        new(@"\{Binding[^}]*?\bPath\s*=\s*(?<p>[\p{L}\p{Nd}_][\p{L}\p{Nd}_\.\[\]]*)", RegexOptions.Compiled);

    // {Binding Имя.Свойства ...}   -> группа p
    private static readonly Regex RxBindingPathShort =
        new(@"\{Binding\s+(?<p>[\p{L}\p{Nd}_][\p{L}\p{Nd}_\.\[\]]*)[^}]*\}", RegexOptions.Compiled);

    // {x:Type prefix:TypeName}     -> группа qname = "prefix:TypeName"
    private static readonly Regex RxXType =
        new(@"\{x:Type\s+(?<qname>[\p{L}_][\p{L}\p{Nd}_]*:[\p{L}_][\p{L}\p{Nd}_]*)\}", RegexOptions.Compiled);

    // {x:Static prefix:Type.Member} -> группа qname = "prefix:Type.Member"
    private static readonly Regex RxXStatic =
        new(@"\{x:Static\s+(?<qname>[\p{L}_][\p{L}\p{Nd}_]*:[\p{L}_][\p{L}\p{Nd}_]*\.[\p{L}_][\p{L}\p{Nd}_]*)\}", RegexOptions.Compiled);

    // {d:DesignInstance Type=prefix:TypeName}  или {d:DesignInstance prefix:TypeName ...}
    private static readonly Regex RxDesignInstance =
        new(@"\{d:DesignInstance\b[^}]*?(?:Type\s*=\s*)?(?<qname>[\p{L}_][\p{L}\p{Nd}_]*:[\p{L}_][\p{L}\p{Nd}_]*)}", RegexOptions.Compiled);

    /// <summary>
    /// Возвращает строки вида "Full.Type.Name.Property" по ВСЕМ использованным свойствам из DataContext
    /// (учитывая обычный корень, DataTemplate DataType и d:DesignInstance).
    /// </summary>
    public static IReadOnlyCollection<string> GetUsedDataContextProperties(Compilation compilation, string xamlText)
    {
        if (compilation == null) throw new ArgumentNullException(nameof(compilation));
        if (xamlText == null) throw new ArgumentNullException(nameof(xamlText));

        // 0) убрать XML-комментарии
        var uncommented = Regex.Replace(xamlText, @"<!--.*?-->", "", RegexOptions.Singleline);

        // 1) XDocument
        var doc = XDocument.Parse(uncommented, LoadOptions.PreserveWhitespace);
        var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");

        // 3) xmlns-префиксы → clr-namespace
        var xmlnsMap = BuildClrNamespaceMap(root);

        // 4) Базовые типы: x:Class и <Root.DataContext>...
        var (viewRootType, dataContextType) = ResolveRootTypes(compilation, root, xmlnsMap);

        // 5) Собираем все пути биндингов по всему XAML (включая элементные <Binding Path="...">)
        var allBindingPaths = ExtractBindingPaths(uncommented, doc);

        var result = new HashSet<string>(StringComparer.Ordinal);

        // 6) Резолвим относительно обычных корней
        foreach (var path in allBindingPaths)
        {
            var segs = SplitPath(path);
            if (segs.Length == 0) continue;

            if (dataContextType != null)
                foreach (var step in ResolveChain(compilation, dataContextType, segs))
                    result.Add(step);

            if (viewRootType != null)
                foreach (var step in ResolveChain(compilation, viewRootType, segs))
                    result.Add(step);
        }

        // 7) Отдельные скоупы: DataTemplate DataType
        foreach (var (tplType, subtree) in EnumerateDataTemplateScopes(compilation, xmlnsMap, doc))
        {
            var subtreePaths = ExtractBindingPathsFromSubtree(subtree);
            foreach (var p in subtreePaths)
            {
                var segs = SplitPath(p);
                if (segs.Length == 0) continue;

                foreach (var step in ResolveChain(compilation, tplType, segs))
                    result.Add(step);
            }
        }

        // 8) Отдельные скоупы: d:DataContext = {d:DesignInstance ...}
        foreach (var (designType, subtree) in EnumerateDesignInstanceScopes(compilation, xmlnsMap, doc))
        {
            var subtreePaths = ExtractBindingPathsFromSubtree(subtree);
            foreach (var p in subtreePaths)
            {
                var segs = SplitPath(p);
                if (segs.Length == 0) continue;

                foreach (var step in ResolveChain(compilation, designType, segs))
                    result.Add(step);
            }
        }

        // 9) Статические члены через {x:Static prefix:Type.Member}
        foreach (var (prefix, typeName, member) in ExtractXStaticMembers(uncommented))
        {
            if (!xmlnsMap.TryGetValue(prefix, out var map)) continue;

            var metadata = $"{map.clrNs}.{typeName}";
            if (compilation.GetTypeByMetadataName(metadata) is not ITypeSymbol t) continue;

            var sym = t.GetMembers(member).FirstOrDefault(m =>
                m.IsStatic && (m is IPropertySymbol || m is IFieldSymbol));
            if (sym != null)
                result.Add($"{TrimGlobal(t)}.{sym.Name}");
        }

        return result.OrderBy(s => s).ToArray();
    }

    // ===== Helpers =====

    private static string[] SplitPath(string raw) =>
        raw.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries)
           .Select(s => s.Trim())
           .Where(s => s.Length > 0)
           .ToArray();

    private static IEnumerable<string> ExtractBindingPaths(string fullText, XDocument doc)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);

        // Атрибутные биндинги в произвольном тексте
        foreach (Match m in RxBindingPathNamed.Matches(fullText))
            set.Add(m.Groups["p"].Value);

        foreach (Match m in RxBindingPathShort.Matches(fullText))
            set.Add(m.Groups["p"].Value);

        // Элементные <Binding Path="...">
        foreach (var el in doc.Descendants().Where(e => e.Name.LocalName == "Binding"))
        {
            var p = el.Attributes().FirstOrDefault(a => a.Name.LocalName == "Path")?.Value;
            if (!string.IsNullOrWhiteSpace(p)) set.Add(p!);
        }

        return set;
    }

    private static IEnumerable<(string prefix, string typeName, string member)> ExtractXStaticMembers(string fullText)
    {
        foreach (Match m in RxXStatic.Matches(fullText))
        {
            var qn = m.Groups["qname"].Value; // prefix:Type.Member
            var parts = qn.Split(':');
            if (parts.Length != 2) continue;

            var prefix = parts[0];
            var typeMember = parts[1];
            var dot = typeMember.LastIndexOf('.');
            if (dot <= 0 || dot >= typeMember.Length - 1) continue;

            var typeName = typeMember[..dot];
            var member = typeMember[(dot + 1)..];
            yield return (prefix, typeName, member);
        }
    }

    private static IEnumerable<string> ExtractBindingPathsFromSubtree(XElement subtree)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);

        // Элементные <Binding Path="..."> внутри поддерева
        foreach (var el in subtree.Descendants().Where(e => e.Name.LocalName == "Binding"))
        {
            var p = el.Attributes().FirstOrDefault(a => a.Name.LocalName == "Path")?.Value;
            if (!string.IsNullOrWhiteSpace(p)) set.Add(p!);
        }

        // Атрибутные биндинги на элементах поддерева
        foreach (var el in subtree.DescendantsAndSelf())
        {
            foreach (var a in el.Attributes())
            {
                var v = a.Value;
                if (string.IsNullOrEmpty(v)) continue;

                var m1 = RxBindingPathNamed.Match(v);
                if (m1.Success) set.Add(m1.Groups["p"].Value);

                var m2 = RxBindingPathShort.Match(v);
                if (m2.Success) set.Add(m2.Groups["p"].Value);
            }
        }

        return set;
    }

    private static Dictionary<string, (string clrNs, string? asm)> BuildClrNamespaceMap(XElement root)
    {
        var map = new Dictionary<string, (string clrNs, string? asm)>(StringComparer.Ordinal);
        foreach (var a in root.Attributes().Where(a => a.IsNamespaceDeclaration))
        {
            var prefix = a.Name.LocalName == "xmlns" ? "" : a.Name.LocalName;
            var val = a.Value;
            if (!val.StartsWith("clr-namespace:", StringComparison.Ordinal)) continue;

            var parts = val.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            var clrNs = parts[0].Substring("clr-namespace:".Length);
            string? asm = parts.FirstOrDefault(p => p.StartsWith("assembly:", StringComparison.Ordinal))?.Substring("assembly:".Length);
            map[prefix] = (clrNs, asm);
        }
        return map;
    }

    private static (ITypeSymbol? viewRootType, ITypeSymbol? dataContextType)
        ResolveRootTypes(Compilation compilation, XElement root, Dictionary<string, (string clrNs, string? asm)> xmlnsMap)
    {
        // x:Class
        XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";
        ITypeSymbol? viewRoot = null;
        var xClass = (string?)root.Attribute(xNs + "Class");
        if (!string.IsNullOrWhiteSpace(xClass))
            viewRoot = compilation.GetTypeByMetadataName(xClass!);

        // <Root.DataContext> <prefix:Type/> </Root.DataContext>
        ITypeSymbol? dc = null;
        var dcNode = root.Elements().FirstOrDefault(e => e.Name.LocalName.EndsWith(".DataContext", StringComparison.Ordinal));
        if (dcNode != null)
        {
            var vmEl = dcNode.Elements().FirstOrDefault();
            if (vmEl != null)
            {
                var prefix = root.GetPrefixOfNamespace(vmEl.Name.Namespace) ?? "";
                if (xmlnsMap.TryGetValue(prefix, out var map))
                {
                    var metadata = $"{map.clrNs}.{vmEl.Name.LocalName}";
                    dc = compilation.GetTypeByMetadataName(metadata);
                }
            }
        }

        // d:DataContext="{d:DesignInstance Type={x:Type vm:SomeViewModel}}"
        if (dc == null)
        {
            XNamespace dNs = "http://schemas.microsoft.com/expression/blend/2008";
            var dDataContextAttr = root.Attribute(dNs + "DataContext");
            if (dDataContextAttr != null)
            {
                var val = dDataContextAttr.Value;
                var m = RxDesignInstance.Match(val);
                if (m.Success)
                {
                    var qname = m.Groups["qname"].Value; // prefix:TypeName
                    var parts = qname.Split(':');
                    if (parts.Length == 2)
                    {
                        var prefix = parts[0];
                        var typeName = parts[1];
                        if (xmlnsMap.TryGetValue(prefix, out var map))
                        {
                            var metadata = $"{map.clrNs}.{typeName}";
                            dc = compilation.GetTypeByMetadataName(metadata);
                        }
                    }
                }
            }
        }

        return (viewRoot, dc);
    }

    private static IEnumerable<(ITypeSymbol templateType, XElement subtree)>
        EnumerateDataTemplateScopes(Compilation compilation, Dictionary<string, (string clrNs, string? asm)> xmlnsMap, XDocument doc)
    {
        foreach (var dt in doc.Descendants().Where(e => e.Name.LocalName == "DataTemplate"))
        {
            var dtAttr = dt.Attributes().FirstOrDefault(a => a.Name.LocalName == "DataType")?.Value;
            if (string.IsNullOrWhiteSpace(dtAttr)) continue;

            var m = RxXType.Match(dtAttr);
            if (!m.Success) continue;

            var qn = m.Groups["qname"].Value; // prefix:TypeName
            var parts = qn.Split(':');
            if (parts.Length != 2) continue;

            var prefix = parts[0];
            var typeName = parts[1];

            if (!xmlnsMap.TryGetValue(prefix, out var map)) continue;

            var metadata = $"{map.clrNs}.{typeName}";
            var t = compilation.GetTypeByMetadataName(metadata);
            if (t is ITypeSymbol ts)
                yield return (ts, dt);
        }
    }

    private static IEnumerable<(ITypeSymbol designType, XElement subtree)>
        EnumerateDesignInstanceScopes(Compilation compilation, Dictionary<string, (string clrNs, string? asm)> xmlnsMap, XDocument doc)
    {
        // d: http://schemas.microsoft.com/expression/blend/2008
        var dNs = (XNamespace)"http://schemas.microsoft.com/expression/blend/2008";

        foreach (var el in doc.Descendants())
        {
            // d:DataContext на элементе
            var attr = el.Attribute(dNs + "DataContext");
            if (attr == null) continue;

            var val = attr.Value;
            if (string.IsNullOrWhiteSpace(val)) continue;

            var m = RxDesignInstance.Match(val);
            if (!m.Success) continue;

            var qname = m.Groups["qname"].Value; // prefix:TypeName
            var parts = qname.Split(':');
            if (parts.Length != 2) continue;

            var prefix = parts[0];
            var typeName = parts[1];

            if (!xmlnsMap.TryGetValue(prefix, out var map)) continue;

            var metadata = $"{map.clrNs}.{typeName}";
            if (compilation.GetTypeByMetadataName(metadata) is ITypeSymbol t)
                yield return (t, el);
        }
    }

    private static IEnumerable<string> ResolveChain(Compilation compilation, ITypeSymbol rootType, string[] segments)
    {
        var output = new List<string>();
        ITypeSymbol? current = rootType;

        for (int i = 0; i < segments.Length && current != null; i++)
        {
            var seg = segments[i];

            // индексаторы: Items[0] -> "Items"
            var name = seg;
            var bracket = seg.IndexOf('[');
            if (bracket > 0) name = seg[..bracket];

            var prop = GetPropertyIncludingBases(current, name);
            if (prop == null) break;

            output.Add($"{TrimGlobal(current)}.{prop.Name}");

            current = GetElementTypeIfEnumerable(prop.Type) ?? prop.Type;
        }

        return output;
    }

    private static string TrimGlobal(ITypeSymbol t) =>
        t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
         .Replace("global::", "", StringComparison.Ordinal);

    private static IPropertySymbol? GetPropertyIncludingBases(ITypeSymbol type, string name)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            var p = t.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (p != null) return p;
        }
        return null;
    }

    private static ITypeSymbol? GetElementTypeIfEnumerable(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol arr) return arr.ElementType;

        if (type is INamedTypeSymbol nt && nt.IsGenericType &&
            nt.ConstructedFrom?.ToDisplayString() == "System.Collections.Generic.IEnumerable<T>")
            return nt.TypeArguments[0];

        var ienum = type.AllInterfaces.FirstOrDefault(i =>
            i.IsGenericType &&
            i.ConstructedFrom?.ToDisplayString() == "System.Collections.Generic.IEnumerable<T>");
        return ienum?.TypeArguments[0];
    }
}