using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Analyzers;

public class CollectTypesUsedInXaml : AbstractAnalyzer
{
    public CollectTypesUsedInXaml(bool inOther)
    {
        InOther = inOther;
    }

    public override async Task Process(AnalyzerProjectData projectData, CancellationToken token)
    {
        HashSet<string> usedInXaml = [];
        
        // Regex for element tags: <prefix:TypeName ...>
        var tagRegex = new System.Text.RegularExpressions.Regex(@"<\s*(\w+):(\w+)", System.Text.RegularExpressions.RegexOptions.Compiled);

        // Regex for {x:Type prefix:TypeName}
        var xTypeRegex = new System.Text.RegularExpressions.Regex(@"\{x:Type\s+(\w+):(\w+)\}", System.Text.RegularExpressions.RegexOptions.Compiled);


        var lst = projectData.FindAllXamlFiles()
            .ToList();

        if(lst.Count==0) return;

        foreach (var (content, _) in lst)
        {
            if (token.IsCancellationRequested) return;

            foreach (System.Text.RegularExpressions.Match match in tagRegex.Matches(content))
            {
                var typeTag = match.Groups[2].Value;
                usedInXaml.Add(typeTag);
            }

            foreach (System.Text.RegularExpressions.Match match in xTypeRegex.Matches(content))
            {
                var typeTag = match.Groups[2].Value;
                usedInXaml.Add(typeTag);
            }
        }

        foreach (var typeName in usedInXaml)
        {
            if (token.IsCancellationRequested) return;

            foreach (var analyzedProject in projectData.Data.AnalyzedProjects)
            {
                var type = analyzedProject.AllTypes.FirstOrDefault(t => t.Name == typeName);
                if (type != null)
                {
                    projectData.AddUsed(type);
                }
            }
        }
    }
}