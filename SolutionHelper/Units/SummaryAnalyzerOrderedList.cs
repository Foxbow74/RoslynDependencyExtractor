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
                new TypeSymbolCollector(),
                new MembersCollector(),

                new DocumentUsageAnalyzer(),

                new AppConfigTypeUsageCollector(),
                new XamlTypeUsageCollector(),

                new TypeExceptionUsageAnalyzer(),
                new AspNetControllerAnalyzer(),
                //new TypeReflectionUsageAnalyzer(),
                new PrepareDataAnalyzer(),

                new AttributedTypesAnalyzer(),
                new TypeReflectionCollector("Assignable From Collector", nameof(Type.IsAssignableFrom), AnalyzerState.UsedAsAssignableFrom),
                new TypeReflectionCollector("Subclass Of Collector", nameof(Type.IsSubclassOf), AnalyzerState.UsedAsSubclassOf),
                
                new TypeReflectionUsageAnalyzer(),

                new TypeUsageAnalyzer(),

                new AttributeReflectionUsageAnalyzer(),
                new AttributedMemberAnalyzer(),
                new XamlMemberUsageCollector(),
                new DependencyPropertyAnalyzer(),
                
                new PrepareDataAnalyzer(),
                new CheckMethodsUsedByInterface(),
                new FinalReportGenerator()
            ];
        }
    }
}
