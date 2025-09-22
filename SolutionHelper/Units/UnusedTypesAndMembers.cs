using SolutionHelper.Analyzers;
using SolutionHelper.Infrastructure;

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
                new AssignableFromCollector(),
                new SubclassOfCollector(),
                new AssignableFromAnalyzer(),
                new SubclassOfAnalyzer(),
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
