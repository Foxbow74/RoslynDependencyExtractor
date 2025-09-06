using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SolutionHelper.Infrastructure;

public static class XamlAnalyzerHelper
{
    private static readonly Regex CommentRegex = new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);

    public static IEnumerable<(string xaml, XElement root, Dictionary<string, (string clrNs, string asm)> xmlnsMap)> EnumerateXamlDocuments(AnalyzerProjectData projectData, bool includeReferences = false)
    {
        foreach (var (content, _) in projectData.FindAllXamlFiles(includeReferences))
        {
            var uncommented = CommentRegex.Replace(content, "");
            var doc = XDocument.Parse(uncommented, LoadOptions.PreserveWhitespace);
            var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");
            var xmlnsMap = XamlDataContextUsage.BuildClrNamespaceMap(root);
            yield return (uncommented, root, xmlnsMap);
        }
    }
}
