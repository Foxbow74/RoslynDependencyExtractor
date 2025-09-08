using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace SolutionHelper;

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

public class UnuusedClass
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
}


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