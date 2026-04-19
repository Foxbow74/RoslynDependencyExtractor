using SolutionHelper.Analyzers;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Units
{
    public class SummaryAnalyzerOrderedList
    {
        public CancellationTokenSource CancelationTokenSource { get; } = new();

        public IAnalyzerEx[] Analyzers { get; }

        public SummaryAnalyzerOrderedList()
        {
            Analyzers =
            [
                new Analyzer1TypeCollector(),
                new Analyzer2MembersCollector(),

                new Analyzer3SourceCodeAnalyze(),

                new Analyzer4AppConfigTypeUsageCollector(),
                new Analyzer5XamlTypeUsageCollector(),

                new Analyzer6TypeExceptionUsage(),
                new Analyzer7AspNetController(),
                //new TypeReflectionUsageAnalyzer(),
                new Analyzer8PrepareData(),

                new Analyzer9AttributedTypes(),
                new AnalyzerATypeReflectionCollector("Assignable From Collector", nameof(Type.IsAssignableFrom), AnalyzerState.UsedAsAssignableFrom),
                new AnalyzerATypeReflectionCollector("Subclass Of Collector", nameof(Type.IsSubclassOf), AnalyzerState.UsedAsSubclassOf),
                
                new AnalyzerBTypeReflectionUsage(),

                new AnalyzerCTypeUsage(),

                new AnalyzerDAttributeReflectionUsage(),
                new AnalyzerEAttributedMember(),
                new AnalyzerFXamlMemberUsageCollector(),
                new AnalyzerGDependencyProperty(),
                
                new Analyzer8PrepareData(),
                new AnalyzerHCheckMethodsUsedByInterface(),
                new FinalReportGenerator()
            ];
        }
    }
}
