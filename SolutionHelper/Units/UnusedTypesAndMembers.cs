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
                new TypeReflectionCollector("Assignable From Collector", nameof(System.Type.IsAssignableFrom), AnalyzerState.UsedAsAssignableFrom),
                new TypeReflectionCollector("Subclass Of Collector", nameof(System.Type.IsSubclassOf), AnalyzerState.UsedAsSubclassOf),
                new TypeReflectionUsageAnalyzer(),
                new XamlTypeUsageCollector(),
                new AppConfigTypeUsageCollector(),
                new TypeExceptionUsageAnalyzer(),
                new TypeUsageAnalyzer(),
                new MembersCollector(),
                new AttributeReflectionUsageAnalyzer(),
                new AttributeMemberUsageAnalyzer(),
                new AttributedMemberAnalyzer(),
                new XamlMemberUsageCollector(),
                new MemberUsageAnalyzer(),
                new DependencyPropertyAnalyzer(),
                new AspNetControllerAnalyzer(),
                new FinalReportGenerator()
            ];


        }

    }
}
