#define TEST

using System.Diagnostics;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using SolutionHelper.Units;
using System.Text;


namespace DependencyExtractorTests
{
    public class ExtractorTest: AbstractExtractorTest
    {
        [Fact]
        public void TestUnusedTypesAndMembers()
        {
            AnalyzerBundle.Degree = 1;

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
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.UnusedNestedClass
                         SolutionHelper.Samples.UnusedStaticClass
                         SolutionHelper.Infrastructure.XamlDataContextUsage.BindingInfo.EqualityContract
                         SolutionHelper.Samples.DummyMemberSampleRecord.UnusedField
                         SolutionHelper.Samples.IDummySampleInterface.UnusedProperty
                         SolutionHelper.Samples.DummyMemberSampleClass.UnusedProperty
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.UnusedNested()
                         SolutionHelper.Samples.DummyMemberSampleRecord.EqualityContract
                         SolutionHelper.Samples.DummyMemberSampleStruct.UnusedField
                         SolutionHelper.Samples.UnusedClass
                         SolutionHelper.Samples.DependencyObj.UnusedGenericTask()
                         SolutionHelper.Samples.DummyMemberSampleRecord.UnusedProperty
                         SolutionHelper.Samples.DummySampleEnum.UnusedOne
                         SolutionHelper.Samples.DummyMemberSampleClass.UnusedField
                         SolutionHelper.Samples.DummyMemberSampleStruct.UnusedMethod()
                         SolutionHelper.Samples.DummyMemberSampleClass.UnusedMethod()
                         SolutionHelper.Samples.IDummySampleInterface.UnusedMethod()
                         SolutionHelper.Samples.DependencyExtension.UnusedGetStringVal(System.Windows.UIElement)
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.UnusedInstance
                         SolutionHelper.Samples.DummyMemberSampleStruct.UnusedProperty
                         SolutionHelper.Samples.CollectByAttribute.UnusedField
                         SolutionHelper.Samples.CollectByAttribute.UnusedMethod()
                         SolutionHelper.Samples.CollectByAttribute.UnusedProperty
                         SolutionHelper.Samples.DummyContainer.IDummySampleInterface
                         SolutionHelper.Samples.DummyContainer.DummySampleEnum
                         SolutionHelper.Samples.DummyContainer.DummyMemberSampleRecord
                         SolutionHelper.Samples.DummyContainer.DummyMemberSampleClass
                         SolutionHelper.Samples.DummyContainer.DummyMemberSampleStruct
                         SolutionHelper.Samples.DummyContainer.CollectByAttribute
                         SolutionHelper.Samples.DummyContainer.DummySampleDelegate
                         SolutionHelper.Infrastructure.XamlDocumentCache.Clear()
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
   }
}