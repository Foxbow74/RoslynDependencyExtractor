using System.Windows.Controls;
using System.Windows.Data;

namespace SolutionHelper.Samples;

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

    public void UsedExecute()
    {

    }

}