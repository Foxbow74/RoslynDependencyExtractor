using System.Diagnostics;
using Microsoft.CodeAnalysis;
using System.Xml.Linq;
using SolutionHelper.Tabs;
using SolutionHelper.Extensions;

namespace SolutionHelper.Infrastructure;

public static class XamlEventUsage
{
    public static IEnumerable<(string className, string handler)> GetUsedEventHandlers(Compilation compilation,
        CachedXamlDocument xaml, AnalyzerProjectData projectData)
    {
        if (compilation == null) throw new ArgumentNullException(nameof(compilation));
        if (xaml == null) throw new ArgumentNullException(nameof(xaml));

        var doc = xaml.Document;
        var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");

        XNamespace xNs = "http://schemas.microsoft.com/winfx/2006/xaml";
        var className = root.Attribute(xNs + "Class")?.Value;
        if (string.IsNullOrEmpty(className)) yield break;

        var classType = compilation.GetTypeByMetadataName(className);
        var methods = classType?.GetMembers().OfType<IMethodSymbol>().ToList()??[];

        var xmlnsMap = xaml.XmlnsMap;

        foreach (var el in doc.Descendants())
        {
            var local = el.Name.LocalName;
            INamedTypeSymbol? type = null;
            
            if (el.Name.NamespaceName == "http://schemas.microsoft.com/winfx/2006/xaml/presentation")
            {
                type = compilation.GetTypeByMetadataName($"System.Windows.Controls.{local}")
                       ?? compilation.GetTypeByMetadataName($"System.Windows.{local}");
            }
            else
            {
                var prefix = el.GetPrefixOfNamespace(el.Name.Namespace) ?? string.Empty;
                if (xmlnsMap.TryGetValue(prefix, out var map))
                {
                    var metadata = $"{map.clrNs}.{local}";
                    type = compilation.GetTypeByMetadataName(metadata);

                    if (type == null)
                    {
                        var types = compilation.GlobalNamespace.GetNamespaceTypesRecursive().Where(e => e.Name == local).ToList();
                        foreach (var symbol in types)
                        {
                            if (symbol.ContainingAssembly.GetAttributes()
                                .Where(a => a.AttributeClass?.Name == "XmlnsDefinitionAttribute")
                                .Any(a => a.ConstructorArguments.Any(v => v.Value is string s && s == el.Name.NamespaceName)))
                            {
                                type = symbol;
                                break;
                            }
                        }

                        if (type == null)
                        {
                            continue;
                            types = projectData.AllTypes.Where(s => s.ToDisplayString().Contains(metadata)).ToList();
                            Debug.WriteLine(metadata);
                            throw new NotImplementedException();

                        }
                    }
                }
            }
            
            foreach (var attr in el.Attributes())
            {
                if (attr.IsNamespaceDeclaration) continue;
                
                if (methods.Any(e => e.Name == attr.Value))
                {
                    yield return (className, attr.Value);
                }
            }

            if (type == null) continue;
            var eventNames = type.GetMembers().OfType<IEventSymbol>().Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
            foreach (var baseType in type.BaseTypes())
            {
                foreach (var eventSymbol in baseType.GetMembers().OfType<IEventSymbol>().Select(e => e.Name).ToHashSet(StringComparer.Ordinal))
                {
                    eventNames.Add(eventSymbol);
                }
            }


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
