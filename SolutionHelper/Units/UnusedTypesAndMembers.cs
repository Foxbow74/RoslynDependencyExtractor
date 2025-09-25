using SolutionHelper.Analyzers;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;

namespace SolutionHelper.Units
{
    public class UnusedTypesAndMembers
    {
        public CancellationTokenSource CancelationTokenSource { get; } = new();

        public IAnalyzerEx[] Analyzers { get; }

        public UnusedTypesAndMembers()
        {
            Analyzers =
            [
                new TypeSymbolCollector(),
                new AttributedTypesAnalyzer(),
                new TypeReflectionCollector("Assignable From Collector", nameof(Type.IsAssignableFrom), AnalyzerState.UsedAsAssignableFrom),
                new TypeReflectionCollector("Subclass Of Collector", nameof(Type.IsSubclassOf), AnalyzerState.UsedAsSubclassOf),
                new TypeReflectionUsageAnalyzer(),
                new XamlTypeUsageCollector(),
                new AppConfigTypeUsageCollector(),
                new TypeExceptionUsageAnalyzer(),
                new TypeUsageAnalyzer(),
                new MembersCollector(),
                new AttributeReflectionUsageAnalyzer(),
                new AttributedMemberAnalyzer(),
                new XamlMemberUsageCollector(),
                new DocumentUsageAnalyzer(),
                new DependencyPropertyAnalyzer(),
                new AspNetControllerAnalyzer(),
                new PrepareDataAnalyzer(),
                new FinalReportGenerator()
            ];


        }

    }
}
