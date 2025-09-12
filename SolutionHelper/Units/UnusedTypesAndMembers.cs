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
                new TypeSymbolCollector(false),
                new TypeSymbolCollector(true),
                new AssignableFromCollector(false),
                new AssignableFromCollector(true),
                new SubclassOfCollector(false),
                new SubclassOfCollector(true),
                new AssignableFromAnalyzer(false),
                new AssignableFromAnalyzer(true),
                new SubclassOfAnalyzer(false),
                new SubclassOfAnalyzer(true),
                new XamlTypeUsageCollector(false),
                new XamlTypeUsageCollector(true),
                new AppConfigTypeUsageCollector(false),
                new AppConfigTypeUsageCollector(true),
                new TypeExceptionUsageAnalyzer(false),
                new TypeExceptionUsageAnalyzer(true),
                new TypeUsageAnalyzer(false),
                new TypeUsageAnalyzer(true),
                new MembersCollector(false),
                new MembersCollector(true),
                new AttributeReflectionUsageAnalyzer(false),
                new AttributeReflectionUsageAnalyzer(true),
                new AttributedMemberAnalyzer(false),
                new AttributedMemberAnalyzer(true),
                new XamlMemberUsageCollector(false),
                new XamlMemberUsageCollector(true),
                new MemberUsageAnalyzer(false),
                new MemberUsageAnalyzer(true),
                new DependencyPropertyAnalyzer(false),
                new DependencyPropertyAnalyzer(true),
                new AspNetControllerAnalyzer(false),
                new AspNetControllerAnalyzer(true),
                new FinalReportGenerator()
            ];


        }

    }
}
