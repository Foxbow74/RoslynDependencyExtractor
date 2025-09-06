using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using SolutionHelper;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using SolutionHelper.Units;
using System.Linq;
using System.Text;

namespace DependencyExtractorTests
{
    public class ExtractorTest: AbstractExtractorTest
    {
        [Fact]
        public void TestUnusedTypesAndMembers()
        {
            var projectData = Bundle.AnalyzerWorkspaceDatas.SelectMany(h => h.AnalyzedProjects).SingleOrDefault(p => p.AssemblyName != GetType().Assembly.GetName().Name);

            Assert.NotNull(projectData);

            var unit = new UnusedTypesAndMembers();

            foreach (var analyzer in unit.Analyzers)
            {
                Bundle.ProcessAnalyzer(analyzer, Progress, unit.CancelationTokenSource.Token).Wait();
            }

            var found = new List<string>();
            
            var unusedTypes = projectData.AllTypes.Except(projectData.Data.UsedTypes).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();
            var unusedMembers = projectData.AllMembers.Except(projectData.Data.UsedMembers).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();

            {
                var unusedMembers1 = unusedMembers.Except(GlobalInfo.UsedMembers).ToSymbolHashSet();
                var unusedTypes1 = unusedTypes.Except(GlobalInfo.UsedTypes).ToSymbolHashSet();

                Assert.Equal(unusedMembers1.Count, unusedMembers.Count);
                Assert.Equal(unusedTypes1.Count, unusedTypes.Count);
            }

            foreach (var type in unusedTypes)
            {
                found.Add(type.ToDisplayString());
                Debug.WriteLine(type.ToDisplayString());
            }

            foreach (var symbol in unusedMembers)
            {
                found.Add(symbol.ToDisplayString());
                Debug.WriteLine(symbol.ToDisplayString());
            }

            var remove = """
                         SolutionHelper.FakeClass
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.NestedFakeClass
                         SolutionHelper.FakeStaticClass
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.InstanceFake
                         SolutionHelper.Infrastructure.XamlDataContextUsage.BindingInfo.EqualityContract
                         """.Split(Environment.NewLine);

            foreach (var s in remove)
            {
                found.Remove(s);
            }

            Assert.Empty(found);
        }
    }
}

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
        workspaceViewModel.Opensolution().Wait();

        AnalyzerWorkspaceData = new AnalyzerWorkspaceData(workspaceViewModel);

        Bundle = new Bundle([AnalyzerWorkspaceData]);
        Bundle.Prepare();
    }

    protected Bundle Bundle { get; }

    protected AnalyzerWorkspaceData AnalyzerWorkspaceData { get; }

    protected virtual void UpdateProgress((IAnalyzer, string) tuple)
    {
    }

    public IProgress<(IAnalyzer, string)> Progress { get; }

    public MSBuildWorkspace Workspace { get; }
}

