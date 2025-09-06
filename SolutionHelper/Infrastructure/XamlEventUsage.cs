using Microsoft.CodeAnalysis;
using System.Xml.Linq;

namespace SolutionHelper.Infrastructure;

public static class XamlEventUsage
{
    public static IEnumerable<(string className,string handler)> GetUsedEventHandlers(Compilation c, string xaml)
    {
        if (c == null) throw new ArgumentNullException(nameof(c));
        if (xaml == null) throw new ArgumentNullException(nameof(xaml));

        var doc = XDocument.Parse(xaml, LoadOptions.PreserveWhitespace);
        var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");

        XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";
        var className = root.Attribute(xNs + "Class")?.Value;
        if (string.IsNullOrEmpty(className)) yield break;

        var xmlnsMap = XamlDataContextUsage.BuildClrNamespaceMap(root);

        foreach (var el in doc.DescendantsAndSelf())
        {
            var local = el.Name.LocalName;
            INamedTypeSymbol? type = null;

            if (el.Name.NamespaceName == "http://schemas.microsoft.com/winfx/2006/xaml/presentation")
            {
                type = c.GetTypeByMetadataName($"System.Windows.Controls.{local}")
                       ?? c.GetTypeByMetadataName($"System.Windows.{local}");
            }
            else
            {
                var prefix = el.GetPrefixOfNamespace(el.Name.Namespace) ?? string.Empty;
                if (xmlnsMap.TryGetValue(prefix, out var map))
                {
                    var metadata = $"{map.clrNs}.{local}";
                    type = c.GetTypeByMetadataName(metadata);
                }
            }

            if (type == null) continue;
            var eventNames = type.GetMembers().OfType<IEventSymbol>().Select(e => e.Name).ToHashSet(StringComparer.Ordinal);

            foreach (var attr in el.Attributes())
            {
                if (attr.IsNamespaceDeclaration) continue;
                if (eventNames.Contains(attr.Name.LocalName))
                {
                    yield return (className, attr.Value);
                }
            }
        }
    }
}
