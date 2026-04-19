#define TEST

using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using SolutionHelper.Units;
using System.Text;


namespace DependencyExtractorTests
{
    public class ExtractorTest: AbstractExtractorTest
    {
        [Fact]
        public async Task TestUnusedTypesAndMembers()
        {
            AnalyzerBundle.Degree = 1;

            AnalyzerProjectData? projectData = AnalyzerBundle.AnalyzerWorkspaceDatas.SelectMany(h => h.AnalyzedProjects).SingleOrDefault(p => p.AssemblyName != GetType().Assembly.GetName().Name);

            Assert.NotNull(projectData);

            AnalyzerBundle.AnalyzerWorkspaceDatas[0].IsTarget = true;

            var unit = new SummaryAnalyzerOrderedList();

            foreach (var analyzer in unit.Analyzers)
            {
                await AnalyzerBundle.RunAnalyzerAsync(analyzer,  unit.CancelationTokenSource.Token);
            }

            var found = new List<string>();
            
            var unusedTypes = projectData.AllTypes.Except(AnalyzerState.UsedTypes).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();
            var unusedMembers = projectData.AllMembers.Except(AnalyzerState.UsedMembers).OrderBy(e => e.ToDisplayString()).ToSymbolHashSet();

            foreach (var type in unusedTypes)
            {
                found.Add(type.ToDisplayString());
            }

            foreach (var symbol in unusedMembers)
            {
                found.Add(symbol.ToDisplayString());
            }

            var remove = """
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.UnusedInstance
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.SymbolStringComparer<T>.UnusedNested()
                         SolutionHelper.Infrastructure.NamedTypeSymbolDisplayStringComparer.UnusedNestedClass
                         SolutionHelper.Infrastructure.XamlDataContextUsage.BindingInfo.EqualityContract
                         SolutionHelper.Infrastructure.XamlDocumentCache.Clear()
                         SolutionHelper.Samples.CollectByAttribute.UnusedField
                         SolutionHelper.Samples.CollectByAttribute.UnusedMethod()
                         SolutionHelper.Samples.CollectByAttribute.UnusedProperty
                         SolutionHelper.Samples.DependencyExtension.UnusedGetStringVal(System.Windows.UIElement)
                         SolutionHelper.Samples.DependencyObj.UnusedGenericTask()
                         SolutionHelper.Samples.DummyContainer.DummyMemberSampleClassProperty
                         SolutionHelper.Samples.DummyContainer.DummyMemberSampleRecordProperty
                         SolutionHelper.Samples.DummyContainer.DummyMemberSampleStructProperty
                         SolutionHelper.Samples.DummyContainer.DummySampleDelegateProperty
                         SolutionHelper.Samples.DummyContainer.DummySampleEnumProperty
                         SolutionHelper.Samples.DummyContainer.DummySampleInterfaceProperty
                         SolutionHelper.Samples.DummyMemberSampleClass.DebuggerDisplayMethod()
                         SolutionHelper.Samples.DummyMemberSampleClass.UnusedField
                         SolutionHelper.Samples.DummyMemberSampleClass.UnusedMethod()
                         SolutionHelper.Samples.DummyMemberSampleClass.UnusedProperty
                         SolutionHelper.Samples.DummyMemberSampleRecord.EqualityContract
                         SolutionHelper.Samples.DummyMemberSampleRecord.UnusedField
                         SolutionHelper.Samples.DummyMemberSampleRecord.UnusedProperty
                         SolutionHelper.Samples.DummyMemberSampleStruct.UnusedField
                         SolutionHelper.Samples.DummyMemberSampleStruct.UnusedMethod()
                         SolutionHelper.Samples.DummyMemberSampleStruct.UnusedProperty
                         SolutionHelper.Samples.DummySampleEnum.UnusedOne
                         SolutionHelper.Samples.IDummySampleInterface.UnusedMethod()
                         SolutionHelper.Samples.IDummySampleInterface.UnusedProperty
                         SolutionHelper.Samples.SelfReferenceClass
                         SolutionHelper.Samples.SelfReferenceStaticClass
                         SolutionHelper.Samples.UnusedClass
                         SolutionHelper.Samples.UnusedStaticClass
                         SolutionHelper.Tabs.TreeItems.HeaderedData
                         SolutionHelper.Tabs.TreeItems.HeaderedData.Report()
                         SolutionHelper.Samples.DummyContainer.CollectByAttribute
                         SolutionHelper.Samples.UnusedStaticClass.UnusedStaticMethod()
                         SolutionHelper.Samples.SelfReferenceStaticClass.CommandProperty
                         SolutionHelper.Samples.SelfReferenceClass.SelfType
                         SolutionHelper.Samples.UnusedClass.DummySampleMethod()
                         SolutionHelper.Extensions.RoslynExtensions.IsName(Microsoft.CodeAnalysis.ISymbol?, string)
                         """.Split(Environment.NewLine);

            var notfoundTotal = new List<string>();
            var notfound = new List<string>();

            foreach (string str in remove)
            {
                if (!found.Remove(str))
                {
                    if (projectData.AllTypes.All(sym => sym.ToDisplayString() != str))
                    {
                        if (projectData.AllMembers.All(sym => sym.ToDisplayString() != str))
                        {
                            notfoundTotal.Add(str);
                            continue;
                        }
                    }

                    notfound.Add(str);
                }
            }

            var sb = new StringBuilder();

            if (notfoundTotal.Count > 0)
            {
                sb.AppendLine("Вообще не найдены:");
                foreach (var str in notfoundTotal)
                {
                    sb.AppendLine(str);
                }
                sb.AppendLine("");
            }


            if (notfound.Count > 0)
            {
                sb.AppendLine("Ошибочно найдены использования:");
                foreach (var str in notfound)
                {
                    if (AnalyzerState.UsedTypes.Any(sym => sym.ToDisplayString() == str))
                    {
                        sb.AppendLine("type " + str);
                    }
                    else if(AnalyzerState.UsedMembers.Any(sym => sym.ToDisplayString() == str))
                    {
                        sb.AppendLine("member " + str);
                    }
                    else
                    {
                        sb.AppendLine("ээээээ " + str);
                    }
                }
            }

            if (found.Count > 0)
            {
                sb.AppendLine("Причислены к неиспользуемым:");
                foreach (var str in found)
                {
                    sb.AppendLine(str);
                }
            }

            if (sb.Length > 0)
            {
                Assert.Fail(sb.ToString());
            }
        }
   }
}