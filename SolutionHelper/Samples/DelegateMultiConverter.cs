using System.Globalization;
using System.Windows.Data;

namespace SolutionHelper.Samples;

public class DelegateMultiConverter<T> : IMultiValueConverter
{
    private readonly Func<object[], T> _converterFunc;

    public DelegateMultiConverter(Func<object[], T> converterFunc)
    {
        _converterFunc = converterFunc;

        AnyControl ac = new();
        var v = ac.UsedValue;

        Invoke<IUsedInterface>(s => s.UsedExecute());

        ac.UsedMethod();
    }

    protected void Invoke<TRemoteService>(Action<TRemoteService> action)
    {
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