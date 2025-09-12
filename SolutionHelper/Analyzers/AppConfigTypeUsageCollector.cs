using SolutionHelper.Infrastructure;
using System.Linq;
using System.Xml.Linq;

namespace SolutionHelper.Analyzers;

public class AppConfigTypeUsageCollector : AbstractAnalyzerEx<string>
{
    public AppConfigTypeUsageCollector(bool inOther)
    {
        InOther = inOther;
    }

    protected override IEnumerable<(AnalyzerProjectData, string[])> SlicePortions(IEnumerable<AnalyzerProjectData> projectDatas)
    {
        return SliceBy(projectDatas, d => d.FindAllConfigFiles().Select(c => c.content));
    }

    protected override Task Process(AnalyzerProjectData projectData, string[] configs, CancellationToken token)
    {
        foreach (var config in configs)
        {
            if (token.IsCancellationRequested) return Task.CompletedTask;

            var doc = XDocument.Parse(config, LoadOptions.PreserveWhitespace);
            foreach (var attr in doc.Descendants().Attributes("type"))
            {
                var value = attr.Value;
                var metadata = value.Split(',')[0].Trim();
                foreach (var compilation in projectData.Compilations)
                {
                    var typeSymbol = compilation.GetTypeByMetadataName(metadata);
                    if (typeSymbol != null)
                    {
                        projectData.AddUsed(typeSymbol);
                    }
                }
            }
        }

        return Task.CompletedTask;
    }
}
