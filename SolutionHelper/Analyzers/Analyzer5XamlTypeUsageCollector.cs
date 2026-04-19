using SolutionHelper.Infrastructure;
using SolutionHelper.Samples;
using System.Text.RegularExpressions;

namespace SolutionHelper.Analyzers;

public class Analyzer5XamlTypeUsageCollector : AbstractAnalyzerEx<CachedXamlDocument>
{
    public override string Name => "XAML Type Usage";
    protected override IEnumerable<(AnalyzerProjectData, CachedXamlDocument[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => XamlAnalyzerHelper.EnumerateXamlDocuments(d));
    }

    protected override Task Process(AnalyzerProjectData projectData, CachedXamlDocument[] xamls, CancellationToken token)
    {
        HashSet<string> usedInXaml = [];

        // Regex for element tags: <prefix:TypeName ...>
        var tagRegex = new Regex(@"[<\{\s]\s*(\w+):(\w+)", RegexOptions.Compiled);

        // Regex for {x:Type prefix:TypeName}
        var xTypeRegex = new Regex(@"\{x:Type\s+(\w+):(\w+)\}", RegexOptions.Compiled);

        foreach (var xaml in xamls)
        {
            if (token.IsCancellationRequested) return Task.CompletedTask;

            var doc = xaml.Document;
            var root = doc.Root ?? throw new InvalidOperationException("XAML root not found");

            var xmlnsMap = xaml.XmlnsMap;

            foreach (Match match in tagRegex.Matches(xaml.Text))
            {
                var typeTag = match.Groups[2].Value;

                var prefix = match.Groups[1].Value;
                var typeName = match.Groups[2].Value;

                if (typeName.Contains("DependencyExtension"))
                {

                }

                if (xmlnsMap.TryGetValue(prefix, out var map))
                {
                    var metadata = $"{map.clrNs}.{typeName}";
                    foreach (var compilation in projectData.Compilations)
                    {
                        var typeSymbol = compilation.GetTypeByMetadataName(metadata);
                        if (typeSymbol != null)
                        {
                            projectData.Data.AddUsed(typeSymbol);
                        }
                    }
                }

                usedInXaml.Add(typeTag);
            }

            foreach (Match match in xTypeRegex.Matches(xaml.Text))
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
                            projectData.Data.AddUsed(typeSymbol);
                        }
                    }
                }

                usedInXaml.Add(typeTag);
            }
        }

        foreach (var typeName in usedInXaml)
        {
            if (token.IsCancellationRequested) return Task.CompletedTask;

            foreach (var analyzedProject in projectData.Data.AnalyzedProjects)
            {
                var type = analyzedProject.AllTypes.FirstOrDefault(t => t.Name == typeName);
                if (type != null)
                {
                    projectData.Data.AddUsed(type);
                }
            }
        }

        return Task.CompletedTask;
    }

}
