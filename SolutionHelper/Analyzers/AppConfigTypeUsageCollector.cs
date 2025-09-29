using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Diagnostics;
using System.Xml.Linq;

namespace SolutionHelper.Analyzers;

public class AppConfigTypeUsageCollector : AbstractAnalyzerEx<string>
{
    public override string Name => "AppConfig Types";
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
                foreach (var compilation in projectData.Data.AnalyzedProjects.OrderBy(e=>e!=projectData).SelectMany(p=>p.Compilations))
                {
                    var typeSymbol = compilation.GetTypeByMetadataName(metadata);
                    if (typeSymbol != null)
                    {

                        projectData.Data.AddUsed(typeSymbol);
                        break;
                    }
                }
            }
        }

        return Task.CompletedTask;
    }
}
