using SolutionHelper.Infrastructure;

namespace SolutionHelper.Tabs.TreeItems;

public class DirectoryHierarchyItem(AnalyzerBundle analyzerBundle) : AbstractHierarchyItem
{
    public override int SortOrder => 0;

    public override string Name
    {
        get
        {
            var parent = analyzerBundle.CurrentData.WorkspaceViewModel.Directory;
            if (Parent != null)
            {
                parent = Parent.FullPath;
            }

            if(FullPath.Length<=parent.Length) return FullPath;

            return FullPath.Substring(parent.Length + 1);
        }
    }

    public override int UnusedFields => Children.Sum(e => e.UnusedFields);

    public override int UnusedProps => Children.Sum(e => e.UnusedProps);

    public override int UnusedMethods => Children.Sum(e => e.UnusedMethods);

    public override int UnusedTypes => Children.Sum(e => e.UnusedTypes);
}