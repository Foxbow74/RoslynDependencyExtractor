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
                new TypeCollector(false),
                new TypeCollector(true),
                new CollectAssignableFrom(false),
                new CollectAssignableFrom(true),
                new CheckAssignableFrom(false),
                new CheckAssignableFrom(true),
                new CollectTypesUsedInXaml(false),
                new CollectTypesUsedInXaml(true),
                new CheckTypeExceptionsUsage(false),
                new CheckTypeExceptionsUsage(true),
                new CheckTypeUsage(false),
                new CheckTypeUsage(true),
                new MemberCollector(false),
                new MemberCollector(true),
                new CheckAttributedMembers(false),
                new CheckAttributedMembers(true),
                new CollectMembersUsedInXaml(false),
                new CollectMembersUsedInXaml(true),
                new CheckMembersUsage(false),
                new CheckMembersUsage(true),
                new FinalReport()
            ];


        }

    }
}
