using Microsoft.CodeAnalysis.MSBuild;
using SolutionHelper;
using SolutionHelper.Infrastructure;

namespace DependencyExtractorTests;

public abstract class AbstractExtractorTest
{
    protected AbstractExtractorTest()
    {
        Workspace = MSBuildWorkspace.Create();
        Progress = new Progress<(IAnalyzer,string)>(UpdateProgress);

        string? slnFileName = null;
        for (var dir = Environment.CurrentDirectory;dir!=Directory.GetDirectoryRoot(dir); dir = Directory.GetParent(dir)!.FullName)
        {
            slnFileName = Directory.EnumerateFiles(dir, "RoslynDependencyExtractor.sln").FirstOrDefault();
            if (!string.IsNullOrEmpty(slnFileName))
            {
                break;
            }
        }
        if (string.IsNullOrEmpty(slnFileName))
        {
            Assert.Fail("Solution file RoslynDependencyExtractor.sln not found");
        }

        var workspaceViewModel = new WorkspaceViewModel(null, Workspace, slnFileName, null);
        workspaceViewModel.OpenSolutionAsync().Wait();

        AnalyzerWorkspaceData = new AnalyzerWorkspaceData(workspaceViewModel);

        AnalyzerBundle = new AnalyzerBundle([AnalyzerWorkspaceData]);
        AnalyzerBundle.Prepare();
    }

    protected AnalyzerBundle AnalyzerBundle { get; }

    protected AnalyzerWorkspaceData AnalyzerWorkspaceData { get; }

    protected virtual void UpdateProgress((IAnalyzer, string) tuple)
    {
    }

    public IProgress<(IAnalyzer, string)> Progress { get; }

    public MSBuildWorkspace Workspace { get; }
}