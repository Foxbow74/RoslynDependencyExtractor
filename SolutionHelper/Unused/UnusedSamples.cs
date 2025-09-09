using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace SolutionHelper;

public class AnyControl : Control, IUsedInterface
{
    public static readonly IMultiValueConverter AnyConverter = new DelegateMultiConverter<string>(Convert);

    private static string Convert(object[] arg)
    {
        throw new NotImplementedException();
    }

    public bool UsedValue { get; } = true;

    public bool UsedMethod()
    {
        throw new NotImplementedException();
    }
}

public interface IUsedInterface
{
    bool UsedValue { get; }
    bool UsedMethod();
}

public class DelegateMultiConverter<T> : IMultiValueConverter
{
    private readonly Func<object[], T> _converterFunc;

    public DelegateMultiConverter(Func<object[], T> converterFunc)
    {
        _converterFunc = converterFunc;

        AnyControl ac = new();
        var v = ac.UsedValue;

        ac.UsedMethod();
    }

    #region Implementation of IMultiValueConverter

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        return _converterFunc(values);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    #endregion
}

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
}

public abstract class AbstractIndexProperty
{
    public abstract string this[string key] { get; set; }
}

public class IndexProperty : AbstractIndexProperty
{
    private readonly Dictionary<string, string> _values = new();

    public override string this[string key]
    {
        get => _values[key];
        set => _values[key] = value;
    }
}

public class DummyMemberSampleClass
{
    public int UnusedField;
    public int UnusedProperty { get; set; }
    public void UnusedMethod() { }
}

public struct DummyMemberSampleStruct
{
    public int UnusedField;
    public int UnusedProperty { get; set; }
    public void UnusedMethod() { }
}

public record DummyMemberSampleRecord
{
    public int UnusedField;
    public int UnusedProperty { get; init; }
    public void UnusedMethod() { }
}

public interface IDummySampleInterface
{
    int UnusedProperty { get; }
    void UnusedMethod();
}

public enum DummySampleEnum
{
    UnusedOne
}

public delegate void DummySampleDelegate();

public static class UnusedStaticClass
{
    public static bool UnusedStaticMethod() => true;
}

public class UnusedClass
{
    public bool DummySampleMethod() => true;
}

public class UniteAllDummies
{
    public DummyMemberSampleClass DummyMemberSampleClass { get; set; } = new();
    public DummyMemberSampleStruct DummyMemberSampleStruct { get; set; }
    public DummyMemberSampleRecord DummyMemberSampleRecord { get; set; } = new();
    public IDummySampleInterface? IDummySampleInterface { get; set; }
    public DummySampleEnum DummySampleEnum { get; set; }
    public DummySampleDelegate? DummySampleDelegate { get; set; }

    public UniteAllDummies()
    {
        var t = nameof(DependencyObj.Dep);

        var j = new IndexProperty();
        Debug.WriteLine(j["a"]);
    }
}

