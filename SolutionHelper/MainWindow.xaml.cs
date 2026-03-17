using ICSharpCode.AvalonEdit;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using SolutionHelper.Infrastructure;
using SolutionHelper.Tabs;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SolutionHelper;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MyTraceListener _traceListener;
    private readonly LoadedTabViewModel _loadtab;

    public ICommand CloseTabCommand { get; }

    public ObservableCollection<NotifierBase> Tabs { get; } = [];
    
    public string TitleText => "Static code analyzer";

    public MainWindow()
    {
        if (!MSBuildLocator.IsRegistered)
        {
            MSBuildLocator.RegisterDefaults();
        }

        DataContext = this;

        _loadtab = new LoadedTabViewModel(this);
        Tabs.Add(_loadtab);

        InitializeComponent();

        _traceListener = new MyTraceListener(output);
        Trace.Listeners.Add(_traceListener);


        CloseTabCommand = new DelegateCommand(ExecuteCloseTabCommand, CanExecuteCloseTab);


    }

    private bool CanExecuteCloseTab(object? p)
    {
        return p is AbstractWorkTabViewModel || p is SummaryTabViewModel;
    }

    private void ExecuteCloseTabCommand(object param)
    {
        if (param is AbstractTabViewModel vm)
        {
            vm.OnClose();
            vm.Dispose();
            Tabs.Remove(vm);
        }
    }

    private void ResultTextEditor_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextEditor { DataContext: AbstractWorkTabViewModel vm } editor)
        {
            vm.TextEditor = editor;
        }
        else if (sender is TextEditor { DataContext: SummaryTabViewModel total } teditor)
        {
            total.TextEditor = teditor;
        }
    }

    private void UIElement_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is TextBox tb)
        {
            tb.SelectionStart = 0;
            tb.SelectionLength = tb.Text.Length;
            Clipboard.SetText(tb.Text);
        }
    }

    private void ClearClick(object sender, RoutedEventArgs e)
    {
        _traceListener.Clear();
    }

    public void ExecuteSummaryCommand(WorkspaceViewModel workspaceViewModel)
    {
        _loadtab.ExecuteSummaryCommand(workspaceViewModel);
    }
}

public class UnusedSymbolTemplateSelector : DataTemplateSelector
{
    public DataTemplate MethodDataTemplate { get; set; }

    public DataTemplate PropertyDataTemplate { get; set; }

    public DataTemplate TypeDataTemplate { get; set; }
    
    public DataTemplate FieldDataTemplate { get; set; }

    public override DataTemplate SelectTemplate(object item, DependencyObject container)
    {
        if (item is UnusedSymbolViewModel vm)
        {
            return vm.Kind switch
            {
                SymbolKind.Method => MethodDataTemplate,
                SymbolKind.Property => PropertyDataTemplate,
                SymbolKind.NamedType => TypeDataTemplate,
                SymbolKind.Field => FieldDataTemplate,
                _ => base.SelectTemplate(item, container)
            };
        }
        return base.SelectTemplate(item, container);
    }
}