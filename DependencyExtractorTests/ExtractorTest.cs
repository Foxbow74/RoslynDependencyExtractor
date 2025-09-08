using System.Diagnostics;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using SolutionHelper.Units;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DependencyExtractorTests
{
    public class ExtractorTest: AbstractExtractorTest
    {
        [Fact]
        public void TestUnusedTypesAndMembers()
        {
            var projectData = AnalyzerBundle.AnalyzerWorkspaceDatas.SelectMany(h => h.AnalyzedProjects).SingleOrDefault(p => p.AssemblyName != GetType().Assembly.GetName().Name);

            Assert.NotNull(projectData);

            var unit = new UnusedTypesAndMembers();

            foreach (var analyzer in unit.Analyzers)
            {
                AnalyzerBundle.RunAnalyzerAsync(analyzer, Progress, unit.CancelationTokenSource.Token).Wait();
            }

            var found = new List<string>();
            
            var unusedTypes = projectData.AllTypes.Except(projectData.Data.UsedTypes).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();
            var unusedMembers = projectData.AllMembers.Except(projectData.Data.UsedMembers).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();

            {
                var unusedMembers1 = unusedMembers.Except(AnalyzerState.UsedMembers).ToSymbolHashSet();
                var unusedTypes1 = unusedTypes.Except(AnalyzerState.UsedTypes).ToSymbolHashSet();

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
                         SolutionHelper.UniteAllDummies
                         SolutionHelper.UnusedClass
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.UnusedNestedClass
                         SolutionHelper.UnusedStaticClass
                         SolutionHelper.DummyMemberSampleStruct.UnusedProperty
                         SolutionHelper.IDummySampleInterface.UnusedProperty
                         SolutionHelper.DummyMemberSampleStruct.UnusedMethod()
                         SolutionHelper.DummyMemberSampleRecord.EqualityContract
                         SolutionHelper.DummyMemberSampleClass.UnusedProperty
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.UnusedNested()
                         SolutionHelper.DummyMemberSampleStruct.UnusedField
                         SolutionHelper.DummyMemberSampleRecord.UnusedField
                         SolutionHelper.IDummySampleInterface.UnusedMethod()
                         SolutionHelper.Infrastructure.ConcurrentSymbolHashSet<T>.System.Collections.IEnumerable.GetEnumerator()
                         SolutionHelper.DummySampleEnum.UnusedOne
                         SolutionHelper.DummyMemberSampleRecord.UnusedProperty
                         SolutionHelper.DummyMemberSampleClass.UnusedMethod()
                         SolutionHelper.Infrastructure.XamlDataContextUsage.BindingInfo.EqualityContract
                         SolutionHelper.DummyMemberSampleClass.UnusedField
                         SolutionHelper.DependencyExtension.UnusedGetStringVal(System.Windows.UIElement)
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.UnusedInstance
                         """.Split(Environment.NewLine);

            var notfound = new List<string>();

            foreach (var s in remove)
            {
                if (!found.Remove(s))
                {
                    notfound.Add(s);
                }
            }

            var sb = new StringBuilder();
            foreach (var s in notfound)
            {
                sb.AppendLine($"Not found {s}");
            }

            foreach (var s in found)
            {
                sb.AppendLine($"Found also {s}");
            }

            if (sb.Length > 0)
            {
                Assert.Fail(sb.ToString());
            }
        }

        [Fact]
        public void TestXamlEventHandlerIsUsed()
        {
            var projectData = AnalyzerBundle.AnalyzerWorkspaceDatas
                .SelectMany(h => h.AnalyzedProjects)
                .Single(p => p.AssemblyName != GetType().Assembly.GetName().Name);

            var unit = new UnusedTypesAndMembers();
            foreach (var analyzer in unit.Analyzers)
            {
                AnalyzerBundle.RunAnalyzerAsync(analyzer, Progress, unit.CancelationTokenSource.Token).Wait();
            }

            var methodUsed = projectData.Data.UsedMembers
                .OfType<IMethodSymbol>()
                .Any(m => m.Name == "UIElement_OnMouseUp" && m.ContainingType.Name == "MainWindow");

            Assert.True(methodUsed, "UIElement_OnMouseUp should be detected as used");
        }
    }
}