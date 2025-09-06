using SolutionHelper.Analyzers;
using SolutionHelper.Infrastructure;

namespace SolutionHelper.Units
{
    public class UnusedTypesAndMembers
    {
        public CancellationTokenSource CancelationTokenSource { get; } = new();

        public IAnalyzer[] Analyzers { get; }

        public UnusedTypesAndMembers()
        {
            Analyzers =
            [
                new TypeSymbolCollector(false),
                new TypeSymbolCollector(true),
                new AssignableFromCollector(false),
                new AssignableFromCollector(true),
                new AssignableFromAnalyzer(false),
                new AssignableFromAnalyzer(true),
                new XamlTypeUsageCollector(false),
                new XamlTypeUsageCollector(true),
                new TypeExceptionUsageAnalyzer(false),
                new TypeExceptionUsageAnalyzer(true),
                new TypeUsageAnalyzer(false),
                new TypeUsageAnalyzer(true),
                new PublicMemberCollector(false),
                new PublicMemberCollector(true),
                new AttributedMemberAnalyzer(false),
                new AttributedMemberAnalyzer(true),
                new XamlMemberUsageCollector(false),
                new XamlMemberUsageCollector(true),
                new MemberUsageAnalyzer(false),
                new MemberUsageAnalyzer(true),
                new FinalReportGenerator()
            ];


        }

    }
}
