using System.Windows;
using System.Windows.Input;

namespace SolutionHelper.Samples;

public class SelfReferenceClass
{
    public static Type SelfType { get; } = typeof(SelfReferenceClass);
}


public static class SelfReferenceStaticClass
{
    private static readonly DependencyProperty CommandPrivateProperty = DependencyProperty.RegisterAttached("Command", typeof(ICommand), typeof(SelfReferenceStaticClass), new PropertyMetadata(OnSetCommandCallback));

    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached("Command", typeof(ICommand), typeof(SelfReferenceStaticClass), new PropertyMetadata(OnSetCommandCallback));

    private static void OnSetCommandCallback(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        
    }
}
