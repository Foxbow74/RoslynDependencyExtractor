using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Xml.Linq;

namespace SolutionHelper.Infrastructure;

public sealed class CachedXamlDocument
{
    private CachedXamlDocument(string text, XDocument document, IReadOnlyDictionary<string, (string clrNs, string? asm)> xmlnsMap)
    {
        Text = text;
        Document = document;
        XmlnsMap = xmlnsMap;
    }

    public string Text { get; }

    public XDocument Document { get; }

    public IReadOnlyDictionary<string, (string clrNs, string? asm)> XmlnsMap { get; }

    public static CachedXamlDocument Create(string text)
    {
        var document = XDocument.Parse(text, LoadOptions.PreserveWhitespace);
        var root = document.Root ?? throw new InvalidOperationException("XAML root not found");
        var xmlnsMap = XamlDataContextUsage.BuildClrNamespaceMap(root);
        return new CachedXamlDocument(text, document, xmlnsMap);
    }
}

public static class XamlDocumentCache
{
    private static readonly ConcurrentDictionary<string, Lazy<CachedXamlDocument>> Cache =
        new(StringComparer.Ordinal);

    public static CachedXamlDocument Get(string xaml)
    {
        var lazyDocument = Cache.GetOrAdd(
            xaml,
            static key => new Lazy<CachedXamlDocument>(() => CachedXamlDocument.Create(key),
                LazyThreadSafetyMode.ExecutionAndPublication));

        return lazyDocument.Value;
    }

    public static void Clear() => Cache.Clear();
}
