using SolutionHelper.Infrastructure;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

namespace SolutionHelper.Tabs.TreeItems;

public abstract class AbstractHierarchyItem : NotifierBase
{
    private AbstractHierarchyItem? _parent;

    protected AbstractHierarchyItem()
    {
        var collectionView = CollectionViewSource.GetDefaultView(Children);
        collectionView.SortDescriptions.Add(new SortDescription(nameof(SortOrder), ListSortDirection.Ascending));
        collectionView.SortDescriptions.Add(new SortDescription(nameof(Name), ListSortDirection.Ascending));
    }

    public abstract int SortOrder { get; }

    public ObservableCollection<AbstractHierarchyItem> Children { get; } = new();

    public abstract string Name { get; }

    public string FullPath { get; set; }

    public virtual bool IsEmpty => Children.All(e => e.IsEmpty);

    public Visibility UnusedVisibility => IsEmpty ? Visibility.Collapsed : Visibility.Visible;

    public abstract int UnusedFields { get; }

    public abstract int UnusedProps { get; }

    public abstract int UnusedMethods { get; }

    public abstract int UnusedTypes { get; }

    public AbstractHierarchyItem? Parent
    {
        get => _parent;
        set
        {
            if (Equals(value, _parent)) return;

            if (_parent != null)
            {
                _parent.Children.Remove(this);
            }
            
            _parent = value;
            if (_parent != null)
            {
                _parent.Children.Add(this);
            }
            OnPropertyChanged();
        }
    }

    public void DeleteEmpty()
    {
        foreach (var item in Children.Where(e=>e.IsEmpty).ToList())
        {
            Children.Remove(item);
        }
    }

    protected void OnUnusedChanged()
    {
        OnPropertyChanged(nameof(UnusedVisibility));

        OnPropertyChanged(nameof(UnusedFields));
        OnPropertyChanged(nameof(UnusedProps));
        OnPropertyChanged(nameof(UnusedMethods));
        OnPropertyChanged(nameof(UnusedTypes));

        CollectionViewSource.GetDefaultView(Children).Refresh();

        Parent?.OnUnusedChanged();
    }

}