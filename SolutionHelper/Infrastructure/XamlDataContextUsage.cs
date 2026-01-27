using System.Diagnostics;
using Microsoft.CodeAnalysis;
using SolutionHelper.Tabs;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SolutionHelper.Infrastructure;

public static class XamlDataContextUsage
{
    // ===== Regex (Unicode-friendly) =====

    // {Binding Path=Имя.Свойства}  -> группа p
    private static readonly Regex _rxBindingPathNamed =
        new(@"\{Binding[^}]*?\bPath\s*=\s*(?<p>[\p{L}\p{Nd}_][\p{L}\p{Nd}_\.\[\]]*)", RegexOptions.Compiled);

    // {Binding Имя.Свойства ...}   -> группа p
    private static readonly Regex _rxBindingPathShort =
        new(@"\{Binding\s+(?<p>[\p{L}\p{Nd}_][\p{L}\p{Nd}_\.\[\]]*)[^}]*\}", RegexOptions.Compiled);

    // {x:Type prefix:TypeName}     -> группа qname = "prefix:TypeName"
    private static readonly Regex _rxXType =
        new(@"\{x:Type\s+(?<qname>[\p{L}_][\p{L}\p{Nd}_]*:[\p{L}_][\p{L}\p{Nd}_]*)\}", RegexOptions.Compiled);

    // {x:Static prefix:Type.Member} -> группа qname = "prefix:Type.Member"
    private static readonly Regex _rxXStatic =
        new(@"\{x:Static\s+(?<qname>[\p{L}_][\p{L}\p{Nd}_]*:[\p{L}_][\p{L}\p{Nd}_]*\.[\p{L}_][\p{L}\p{Nd}_]*)\}", RegexOptions.Compiled);

    // {d:DesignInstance Type=prefix:TypeName}  или {d:DesignInstance prefix:TypeName ...}
    private static readonly Regex _rxDesignInstance =
        new(@"\{d:DesignInstance\b[^}]*?(?:Type\s*=\s*)?(?<qname>[\p{L}_][\p{L}\p{Nd}_]*:[\p{L}_][\p{L}\p{Nd}_]*)}", RegexOptions.Compiled);
    
    // ===== Helpers =====

    private static string[] SplitPath(string raw) =>
        raw.Split(['.'], StringSplitOptions.RemoveEmptyEntries)
           .Select(s => s.Trim())
           .Where(s => s.Length > 0)
           .ToArray();

    private static IEnumerable<string> ExtractBindingPaths(string fullText, XDocument doc)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);

        // Атрибутные биндинги в произвольном тексте
        foreach (Match m in _rxBindingPathNamed.Matches(fullText))
            set.Add(m.Groups["p"].Value);

        foreach (Match m in _rxBindingPathShort.Matches(fullText))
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
        foreach (Match m in _rxXStatic.Matches(fullText))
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
            if (!string.IsNullOrWhiteSpace(p)) set.Add(p);
        }

        // Атрибутные биндинги на элементах поддерева
        foreach (var el in subtree.DescendantsAndSelf())
        {
            foreach (var a in el.Attributes())
            {
                var v = a.Value;
                if (string.IsNullOrEmpty(v)) continue;

                var m1 = _rxBindingPathNamed.Match(v);
                if (m1.Success) set.Add(m1.Groups["p"].Value);

                var m2 = _rxBindingPathShort.Match(v);
                if (m2.Success) set.Add(m2.Groups["p"].Value);
            }
        }

        return set;
    }

    public static Dictionary<string, (string clrNs, string? asm)> BuildClrNamespaceMap(XElement root)
    {
        var map = new Dictionary<string, (string clrNs, string? asm)>(StringComparer.Ordinal);
        foreach (var a in root.Attributes().Where(a => a.IsNamespaceDeclaration))
        {
            var prefix = a.Name.LocalName == "xmlns" ? "" : a.Name.LocalName;
            var val = a.Value;
            //if (!val.StartsWith("clr-namespace:", StringComparison.Ordinal)) continue;

            var parts = val.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            var clrNs = parts[0].Substring("clr-namespace:".Length);
            string? asm = parts.FirstOrDefault(p => p.StartsWith("assembly:", StringComparison.Ordinal))?.Substring("assembly:".Length);
            map[prefix] = (clrNs, asm);
        }
        return map;
    }

    private static IEnumerable<(ITypeSymbol templateType, XElement subtree)>
        EnumerateDataTemplateScopes(Compilation compilation, IReadOnlyDictionary<string, (string clrNs, string? asm)> xmlnsMap, XDocument doc)
    {
        foreach (var dt in doc.Descendants().Where(e => e.Name.LocalName == "DataTemplate"))
        {
            var dtAttr = dt.Attributes().FirstOrDefault(a => a.Name.LocalName == "DataType")?.Value;
            if (string.IsNullOrWhiteSpace(dtAttr)) continue;

            var m = _rxXType.Match(dtAttr);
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

    private static IEnumerable<string> ResolveChain(ITypeSymbol rootType, string[] segments)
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
        foreach (var baseType in type.BaseTypes())
        {
            var p = baseType.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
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

    record BindingInfo(string Path, bool HasElementName, bool HasRelativeSource);

    static BindingInfo? ParseViewModelBinding(string raw)
    {
        var s = raw.Trim();
        if (!s.StartsWith("{kts:ViewModelBinding", StringComparison.OrdinalIgnoreCase)) return null;
        s = s.Trim('{', '}').Substring("kts:ViewModelBinding".Length).Trim();

        if (string.IsNullOrWhiteSpace(s)) return new BindingInfo("", false, false);

        // грубый разбор параметров
        var parts = s.Split(',').Select(p => p.Trim()).ToArray();
        string? path = null;
        foreach (var p in parts)
        {
            var kv = p.Split(new[] { '=' }, 2);
            if (kv.Length == 1 && path == null) path = kv[0]; // позиционный Path
        }
        return new BindingInfo(path ?? "", false, false);
    }

    static BindingInfo? ParseBinding(string raw)
    {
        // Быстрый парсер: {Binding}, {Binding Foo}, {Binding Path=Foo}, {Binding Foo, Mode=OneWay} ...
        var s = raw.Trim();
        if (!s.StartsWith("{Binding", StringComparison.OrdinalIgnoreCase)) return null;
        s = s.Trim('{', '}').Substring("Binding".Length).Trim();

        if (string.IsNullOrWhiteSpace(s)) return new BindingInfo("", false, false);

        // грубый разбор параметров
        var parts = s.Split(',').Select(p => p.Trim()).ToArray();
        string? path = null;
        bool hasElementName = false, hasRelative = false;

        foreach (var p in parts)
        {
            var kv = p.Split(new[] { '=' }, 2);
            if (kv.Length == 1 && path == null) path = kv[0]; // позиционный Path
            else if (kv.Length == 2)
            {
                var key = kv[0].Trim();
                var val = kv[1].Trim();
                if (key.Equals("Path", StringComparison.OrdinalIgnoreCase)) path = val;
                if (key.Equals("ElementName", StringComparison.OrdinalIgnoreCase)) hasElementName = true;
                if (key.Equals("RelativeSource", StringComparison.OrdinalIgnoreCase)) hasRelative = true;
            }
        }
        return new BindingInfo(path ?? "", hasElementName, hasRelative);
    }

    public static INamedTypeSymbol? ResolveInitialContext(Compilation compilation, XElement root,
        AnalyzerProjectData projectData)
    {
        if (root == null) return null;

        // 1) Пробуем x:DataType (или просто DataType) на корне
        var xDataType = GetAttr(root, "DataType");

        string? metaName = null;
        if (xDataType != null)
        {
            if (TryExtractXamlTypeName(xDataType.Value, root, out var xamlType))
            {
                metaName = MapXamlTypeToMetadataName(root, xamlType);
                if (metaName != null)
                {
                    var t = compilation.GetTypeByMetadataName(metaName);
                    if (t != null) return t;
                }
            }
        }

        // 2) Пробуем d:DataContext (DesignInstance Type=...)
        var dDataContext = root.Attributes()
            .FirstOrDefault(a => a.Name.LocalName == "DataContext" && IsDesignNamespace(a.Name.NamespaceName));
        if (dDataContext != null)
        {
            if (TryExtractDesignInstanceType(dDataContext.Value, root, out var xamlType))
            {
                metaName = MapXamlTypeToMetadataName(root, xamlType);
                if (metaName != null)
                {
                    var t = compilation.GetTypeByMetadataName(metaName);
                    if (t != null) return t;
                }
            }
        }

        if (metaName != null)
        {
            var generic = metaName + "<";

            var candidates = projectData.Data.AnalyzedProjects
                .SelectMany(e=>e.AllTypes)
                .Where(e => e.ToDisplayString().Contains(generic))
                .ToList();

            if (candidates.Count == 1)
            {
                return candidates[0];
            }
            else
            {
                Debug.WriteLine($"Не найден тип {metaName}, упомянутый в xaml");
                Debugger.Break();
            }
        }

        // 3) Ничего надёжно не нашли — вернём null. Далее экстрактор сможет
        // определить контекст от ItemsSource в ItemTemplate.

        return null;
    }
    
    public static XAttribute? GetAttr(XElement el, string localName)
        => el?.Attributes().FirstOrDefault(a => string.Equals(a.Name.LocalName, localName, StringComparison.Ordinal));

    public static ITypeSymbol? ResolvePropertyType(Compilation compilation, INamedTypeSymbol? contextType, string path)
    {
        if (compilation == null || contextType == null || string.IsNullOrWhiteSpace(path))
            return null;

        // Откидываем привязки вида "A[0]" / "A(…)" / "A/B"
        var cleanPath = path.Trim();
        if (cleanPath.Contains('[') || cleanPath.Contains('(') || cleanPath.Contains('/'))
            cleanPath = cleanPath.Split(new[] { '[', '(', '/' }, 2)[0];

        var segments = cleanPath.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return null;

        ITypeSymbol currentType = contextType;

        foreach (var seg in segments)
        {
            // Находим свойство с именем seg у типа/его базовых/интерфейсов
            var prop = FindPropertyDeep(currentType, seg);
            if (prop == null) return null;

            currentType = prop.Type;
        }

        return currentType;
    }

    // -------------------------
    // PRIVATE HELPERS
    // -------------------------

    private static bool IsDesignNamespace(string? ns)
        => ns != null && ns.Contains("expression/blend/2008", StringComparison.Ordinal);

    /// <summary>
    /// Извлекает XAML-тип из значения вида:
    ///   "{x:Type local:MyVm}"
    ///   "local:MyVm"
    /// Возвращает "prefix:Type", если получилось.
    /// </summary>
    private static bool TryExtractXamlTypeName(string raw, XElement context, out string xamlTypeName)
    {
        xamlTypeName = string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var s = raw.Trim();

        // {x:Type local:Foo}
        var mXType = _rxXType.Match(s);
        if (mXType.Success)
        {
            xamlTypeName = mXType.Groups[1].Value;
            return true;
        }

        // "local:Foo" (прямое указание типа)
        var mDirect = Regex.Match(s, @"^\s*([A-Za-z_]\w*:[A-Za-z_][\w\.]*)\s*$");
        if (mDirect.Success)
        {
            xamlTypeName = mDirect.Groups[1].Value;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Извлекает Type=... из {d:DesignInstance Type=local:MyVm ...}
    /// </summary>
    private static bool TryExtractDesignInstanceType(string raw, XElement context, out string xamlTypeName)
    {
        xamlTypeName = string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var s = raw.Trim();

        // {d:DesignInstance Type=local:Foo, ...}

        foreach (Match m in _rxDesignInstance.Matches(s))
        {
            xamlTypeName = m.Groups[1].Value;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Строим карту префикс → CLR-namespace по xmlns:local="clr-namespace:My.Namespace;assembly=..."
    /// </summary>
    private static Dictionary<string, string> BuildPrefixToClrNamespaceMap(XElement el)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var a in el.AncestorsAndSelf().Attributes())
        {
            if (!a.IsNamespaceDeclaration) continue;

            var prefix = a.Name.LocalName; // "local" у xmlns:local=...
            var val = a.Value?.Trim();

            // интересуют только clr-namespace:...
            if (string.IsNullOrWhiteSpace(val) || !val.StartsWith("clr-namespace:", StringComparison.Ordinal))
                continue;

            var nsPart = val.Substring("clr-namespace:".Length);
            var semicolon = nsPart.IndexOf(';');
            if (semicolon >= 0) nsPart = nsPart.Substring(0, semicolon);
            if (string.IsNullOrWhiteSpace(nsPart)) continue;

            map[prefix] = nsPart.Trim();
        }

        return map;
    }

    /// <summary>
    /// Преобразует "local:Type.Inner" → "My.Namespace.Type.Inner"
    /// (без учёта сборки; Roslyn найдёт тип в текущих компиляциях).
    /// </summary>
    private static string? MapXamlTypeToMetadataName(XElement context, string prefixedTypeName)
    {
        var idx = prefixedTypeName.IndexOf(':');
        if (idx <= 0 || idx == prefixedTypeName.Length - 1) return null;

        var prefix = prefixedTypeName.Substring(0, idx);
        var typeName = prefixedTypeName.Substring(idx + 1); // "Type" или "Outer.Inner"

        var map = BuildPrefixToClrNamespaceMap(context);
        if (!map.TryGetValue(prefix, out var clrNs)) return null;

        // MetadataName: "Namespace.Type" — вложенные в XAML пишутся как Outer.Inner, в MetadataName — тоже через точку,
        // так что просто склеиваем.
        return string.IsNullOrEmpty(clrNs) ? typeName : $"{clrNs}.{typeName}";
    }

    private static IPropertySymbol? FindPropertyDeep(ITypeSymbol type, string name)
    {
        var p = type.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
        if (p != null) return p;

        // Ищем по иерархии классов
        foreach (var baseType in type.BaseTypes())
        {
            p = baseType.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (p != null) return p;
        }

        // Ищем в интерфейсах
        foreach (var itf in type.AllInterfaces)
        {
            p = itf.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();
            if (p != null) return p;
        }

        return null;
    }

    private static readonly XNamespace _dNs = "http://schemas.microsoft.com/expression/blend/2008";


    /// <summary>
    /// Performs a depth-first traversal of the XAML element tree, collecting DataContext property usages.
    /// </summary>
    private static void Walk(
        XElement el,
        INamedTypeSymbol? localCtx,
        Compilation compilation,
        IReadOnlyDictionary<string, (string clrNs, string? asm)> xmlnsMap,
        ConcurrentSymbolHashSet<INamedTypeSymbol> types,
        HashSet<string> result)
    {
        //if (el.Name.LocalName == "DataTemplate")
        //{
        //    var kk = el.Elements().ToList();
        //}

        foreach (var a in el.Attributes())
        {
            var value = a.Value;
            var binding = ParseBinding(value)?? ParseViewModelBinding(value);

            if (binding != null)
            {
                if (binding.Path.Contains("ReferencedObject."))
                {
                    foreach (var symbol in types)
                    {
                        result.Add(symbol.ToDisplayString() + "." + binding.Path.Replace("ReferencedObject.", ""));
                    }
                }

                if (binding is { HasElementName: false, HasRelativeSource: false })
                {
                    var metaName = localCtx?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                        .Replace("global::", "");

                    var path = binding.Path;
                    if (string.IsNullOrWhiteSpace(path)) continue;

                    var segments = path.Split('.');

                    for (var i = 1; i <= segments.Length; i++)
                    {
                        var segment = string.Join(".", Enumerable.Range(0, i).Select(d => segments[d]));
                        if (!string.IsNullOrEmpty(metaName) && !string.IsNullOrEmpty(segment))
                        {
                            result.Add($"{metaName}.{segment}");
                        }
                    }

                    if (a.Name == "ItemsSource")
                    {
                        var sourcePropType = ResolvePropertyType(compilation, localCtx, binding.Path);
                        var elemDataContext = sourcePropType != null
                            ? XamlCollectionHelpers.GetElementType(sourcePropType, compilation)
                            : null;
                        if (elemDataContext != null)
                        {
                            var lst = el.Elements().ToList();
                            if (lst.Count > 0)
                            {
                                foreach (var child in el.Elements())
                                {
                                    Walk(child, elemDataContext, compilation, xmlnsMap, types, result);
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                if (a.Name == "DataType")
                {
                    var m = _rxXType.Match(value);
                    if (m.Success)
                    {
                        var qname = m.Groups[1].Value; // prefix:TypeName
                        var parts = qname.Split(':');
                        if (parts.Length == 2)
                        {
                            var prefix = parts[0];
                            var typeName = parts[1];
                            if (xmlnsMap.TryGetValue(prefix, out var map))
                            {
                                var metadata = $"{map.clrNs}.{typeName}";
                                var dataContext = compilation.GetTypeByMetadataName(metadata);
                                if (dataContext != null)
                                {
                                    types.Add(dataContext);

                                    foreach (var child in el.Elements())
                                    {
                                        Walk(child, dataContext, compilation, xmlnsMap, types, result);
                                    }
                                }
                            }
                        }
                    }
                }

                if (a.Name == _dNs + "DataContext")
                {
                    var m = _rxDesignInstance.Match(value);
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
                                var dataContext = compilation.GetTypeByMetadataName(metadata);
                                if (dataContext != null)
                                {
                                    types.Add(dataContext);

                                    foreach (var child in el.Elements())
                                    {
                                        Walk(child, dataContext, compilation, xmlnsMap, types, result);
                                    }

                                    return;
                                }
                            }
                        }
                    }
                }

                foreach (Match m in _rxXStatic.Matches(value))
                {
                    var qname = m.Groups[1].Value; // prefix:TypeName
                    var parts = qname.Split(':');
                    if (parts.Length == 2)
                    {
                        var prefix = parts[0];
                        var typeName = parts[1];
                        if (xmlnsMap.TryGetValue(prefix, out var map))
                        {
                            var metadata = $"{map.clrNs}.{typeName}";
                            var dataContext = compilation.GetTypeByMetadataName(metadata);
                            if (dataContext != null)
                            {
                                types.Add(dataContext);
                                foreach (var child in el.Elements())
                                {
                                    Walk(child, dataContext, compilation, xmlnsMap, types, result);
                                }
                            }
                            else
                            {
                                result.Add(metadata);
                            }
                        }
                    }
                }
            }
        }

        // 5) Спуск к детям (обычные элементы, кроме DataTemplate, который уже обработан)
        foreach (var child in el.Elements())
        {
            Walk(child, localCtx, compilation, xmlnsMap, types, result);
        }
    }

    /// <summary>
    /// Возвращает строки вида "Full.Type.Name.Property" по ВСЕМ использованным свойствам из DataContext
    /// (учитывая обычный корень, DataTemplate DataType и d:DesignInstance).
    /// </summary>
    public static IReadOnlyCollection<string> GetUsedDataContextProperties(Compilation compilation,
        CachedXamlDocument xaml, AnalyzerProjectData projectData)
    {
        var doc = xaml.Document;

        var result = new HashSet<string>(StringComparer.Ordinal);

        var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");

        var xmlnsMap = xaml.XmlnsMap;

        // 1) начальный контекст (по x:DataType / d:DataContext / DataContext у корня, если удастся вывести)
        var initialContext = ResolveInitialContext(compilation, doc.Root, projectData);
        var types = new ConcurrentSymbolHashSet<INamedTypeSymbol>();
        if (initialContext != null)
        {
            types.Add(initialContext);

            if (initialContext.IsName("ВопросPM"))
            {

            }
        }

        // DFS по элементам
        Walk(doc.Root!, initialContext, compilation, xmlnsMap, types, result);

        var allBindingPaths = ExtractBindingPaths(xaml.Text, doc);

        foreach (var dataContextType in types)
        {
            foreach (var path in allBindingPaths)
            {
                var segs = SplitPath(path);
                if (segs.Length == 0) continue;

                foreach (var step in ResolveChain(dataContextType, segs))
                {
                    result.Add(step);
                }
            }
        }

        foreach (var (tplType, subtree) in EnumerateDataTemplateScopes(compilation, xmlnsMap, doc))
        {
            var subtreePaths = ExtractBindingPathsFromSubtree(subtree);
            foreach (var p in subtreePaths)
            {
                var segs = SplitPath(p);
                if (segs.Length == 0) continue;

                foreach (var step in ResolveChain(tplType, segs))
                    if (result.Add(step))
                    {
                    }
            }
        }

        foreach (var (prefix, typeName, member) in ExtractXStaticMembers(xaml.Text))
        {
            if (!xmlnsMap.TryGetValue(prefix, out var map)) continue;

            var metadata = $"{map.clrNs}.{typeName}";
            if (compilation.GetTypeByMetadataName(metadata) is not ITypeSymbol t) continue;

            var sym = t.GetMembers(member).FirstOrDefault(m => m.IsStatic && (m is IPropertySymbol || m is IFieldSymbol));
            if (sym != null)
            {
                var step = $"{TrimGlobal(t)}.{sym.Name}";
                if (result.Add(step))
                {
                }
            }
        }

        foreach (var type in types)
        {
            projectData.Data.AddUsed(type);
        }

        return result;
    }
}

public static class XamlCollectionHelpers
{
    /// <summary>
    /// Возвращает элементный тип коллекции для ItemsSource и подобных сценариев.
    /// - Массивы → element type массива
    /// - IEnumerable&lt;T&gt;, IReadOnlyList&lt;T&gt;, IList&lt;T&gt;, ICollection&lt;T&gt;, ISet&lt;T&gt;,
    ///   ObservableCollection&lt;T&gt;, ReadOnlyObservableCollection&lt;T&gt;, IQueryable&lt;T&gt;, IAsyncEnumerable&lt;T&gt; → T
    /// - Dictionary&lt;K,V&gt; → KeyValuePair&lt;K,V&gt; (как его видит IEnumerable&lt;...&gt;)
    /// - Негeneric IEnumerable → null
    /// - string → null (считаем скаляром)
    /// </summary>
    public static INamedTypeSymbol? GetElementType(ITypeSymbol type, Compilation compilation)
    {
        if (type == null || compilation == null) return null;

        // string — не считаем коллекцией
        if (type.SpecialType == SpecialType.System_String)
            return null;

        // Массивы
        if (type is IArrayTypeSymbol arr)
            return arr.ElementType as INamedTypeSymbol;

        // Nullable<T> → разворачиваем (на всякий случай)
        if (type is INamedTypeSymbol nt0 &&
            nt0.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = nt0.TypeArguments[0];
        }

        // Список целевых "generic-коллекций/потоков"
        var genericInterfaces = new[]
        {
            "System.Collections.Generic.IEnumerable`1",
            "System.Collections.Generic.IReadOnlyList`1",
            "System.Collections.Generic.IList`1",
            "System.Collections.Generic.ICollection`1",
            "System.Collections.Generic.ISet`1",
            "System.Collections.ObjectModel.ObservableCollection`1",
            "System.Collections.ObjectModel.ReadOnlyObservableCollection`1",
            "System.Linq.IQueryable`1",
            "System.Collections.Generic.IAsyncEnumerable`1"
        }
        .Select(n => compilation.GetTypeByMetadataName(n))
        .Where(s => s != null)
        .Cast<INamedTypeSymbol>()
        .ToArray();

        INamedTypeSymbol? TryMatch(INamedTypeSymbol t)
        {
            // 1) Тип сам — интерфейс вида IFoo<T>
            foreach (var cand in genericInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(t.OriginalDefinition, cand) && t.IsGenericType)
                    return t.TypeArguments[0] as INamedTypeSymbol;
            }

            // 2) Реализация одного из интерфейсов
            foreach (var cand in genericInterfaces)
            {
                var impl = t.AllInterfaces.FirstOrDefault(i =>
                    SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, cand));
                if (impl != null)
                    return impl.TypeArguments[0] as INamedTypeSymbol;
            }

            return null;
        }

        if (type is INamedTypeSymbol nt)
        {
            var elem = TryMatch(nt);
            if (elem != null)
                return elem;

            // Негeneric IEnumerable — элементный тип неизвестен
            var nonGenericIEnum = compilation.GetTypeByMetadataName("System.Collections.IEnumerable");
            if (nonGenericIEnum != null &&
                (SymbolEqualityComparer.Default.Equals(nt, nonGenericIEnum) ||
                 nt.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, nonGenericIEnum))))
            {
                return null;
            }
        }

        return null;
    }
}
