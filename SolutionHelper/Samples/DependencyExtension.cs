using System.Windows;

namespace SolutionHelper.Samples;

public static class DependencyExtension
{
    public static readonly DependencyProperty StringValProperty =
        DependencyProperty.RegisterAttached(
            "StringVal",
            typeof(string),
            typeof(DependencyExtension),
            new PropertyMetadata(default(string)));

    public static void SetStringVal(UIElement element, string value)
    {
        element.SetValue(StringValProperty, value);
    }

    public static string GetStringVal(UIElement element)
    {
        return (string)element.GetValue(StringValProperty);
    }

    public static string UnusedGetStringVal(UIElement element)
    {
        return (string)element.GetValue(StringValProperty);
    }
}