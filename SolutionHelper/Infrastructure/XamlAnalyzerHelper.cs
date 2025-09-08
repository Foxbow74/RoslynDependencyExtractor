using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SolutionHelper.Infrastructure;

public static class XamlAnalyzerHelper
{
    private static readonly Regex CommentRegex = new(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.Compiled);

    public static IEnumerable<string> EnumerateXamlDocuments(AnalyzerProjectData projectData, bool includeReferences = false)
    {
        foreach (var (content, _) in projectData.FindAllXamlFiles(includeReferences))
        {
            var uncommented = CommentRegex.Replace(content, "");
            yield return uncommented;
        }
    }
}
