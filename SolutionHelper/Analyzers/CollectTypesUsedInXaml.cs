using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Text.RegularExpressions;
using System.Xml.Linq;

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
        var tagRegex = new Regex(@"<\s*(\w+):(\w+)", RegexOptions.Compiled);

        // Regex for {x:Type prefix:TypeName}
        var xTypeRegex = new Regex(@"\{x:Type\s+(\w+):(\w+)\}", RegexOptions.Compiled);


        var lst = projectData.FindAllXamlFiles()
            .ToList();

        if(lst.Count==0) return;

        XNamespace dNs = "http://schemas.microsoft.com/expression/blend/2008";

        foreach (var (xaml, _) in lst)
        {
            if (token.IsCancellationRequested) return;


            var uncommented = Regex.Replace(xaml, @"<!--.*?-->", "", RegexOptions.Singleline);

            // 1) XDocument
            var doc = XDocument.Parse(uncommented, LoadOptions.PreserveWhitespace);

            var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");
            var xmlnsMap = XamlDataContextUsage.BuildClrNamespaceMap(root);

            foreach (Match match in tagRegex.Matches(xaml))
            {
                var typeTag = match.Groups[2].Value;

                var prefix = match.Groups[1].Value; 
                var typeName = match.Groups[2].Value; 
                if (xmlnsMap.TryGetValue(prefix, out var map))
                {
                    var metadata = $"{map.clrNs}.{typeName}";
                    foreach (var compilation in projectData.Compilations)
                    {
                        var typeSymbol = compilation.GetTypeByMetadataName(metadata);
                        if (typeSymbol != null)
                        {
                            projectData.AddUsed(typeSymbol);
                        }
                    }
                }

                usedInXaml.Add(typeTag);
            }

            foreach (Match match in xTypeRegex.Matches(xaml))
            {
                var typeTag = match.Groups[2].Value;

                var prefix = match.Groups[1].Value;
                var typeName = match.Groups[2].Value;
                if (xmlnsMap.TryGetValue(prefix, out var map))
                {
                    var metadata = $"{map.clrNs}.{typeName}";
                    foreach (var compilation in projectData.Compilations)
                    {
                        var typeSymbol = compilation.GetTypeByMetadataName(metadata);
                        if (typeSymbol != null)
                        {
                            projectData.AddUsed(typeSymbol);
                        }
                    }
                }

                usedInXaml.Add(typeTag);
            }
        }

        foreach (var typeName in usedInXaml)
        {
            if (token.IsCancellationRequested) return;

            if (typeName.Contains("ЖилищныеУсловияControl"))
            {

            }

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