using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs.TreeItems;

public class DirectoryHierarchyItem(AnalyzerBundle analyzerBundle) : AbstractHierarchyItem
{
    public override int SortOrder => 0;

    public override string Name => Parent == null ? FullPath.Substring(analyzerBundle.CurrentData.WorkspaceViewModel.Directory.Length + 1) : FullPath.Substring(Parent.FullPath.Length + 1);

    public override int UnusedFields => Children.Sum(e => e.UnusedFields);

    public override int UnusedProps => Children.Sum(e => e.UnusedProps);

    public override int UnusedMethods => Children.Sum(e => e.UnusedMethods);

    public override int UnusedTypes => Children.Sum(e => e.UnusedTypes);
}