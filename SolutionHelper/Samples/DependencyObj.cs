using System.Windows;

namespace SolutionHelper.Samples;

public class DependencyObj : DependencyObject
{
    public static readonly DependencyProperty DepProperty = DependencyProperty.Register("Dep",
        typeof(string), typeof(DependencyObj),
        new PropertyMetadata("", PropertyChangeCallback, CoerceValue));

    private static void PropertyChangeCallback(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        throw new NotImplementedException();
    }

    private static object CoerceValue(DependencyObject d, object basevalue)
    {
        throw new NotImplementedException();
    }

    public string Dep
    {
        get => (string)GetValue(DepProperty);
        set => SetValue(DepProperty, value);
    }

    public Task<DummySampleDelegate> GenericTask()
    {
        throw new NotImplementedException();
    }

    public Task<DummySampleDelegate> GenericTask1()
    {
        throw new NotImplementedException();
    }

}