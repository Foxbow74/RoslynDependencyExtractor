using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SolutionHelper.Infrastructure;

public abstract class NotifierBase :
    INotifyPropertyChanged,
    IDisposable
{
    #region Properties

    protected bool IsDisposed { get; private set; }

    #endregion

    #region INotifyPropertyChanged implementation

    /// <summary>
    /// Raised when a property on this object has a new value.
    /// </summary>
    public event PropertyChangedEventHandler PropertyChanged;

    [NotifyPropertyChangedInvocator]
    protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
    {
        if (propertyName != null)
            OnPropertyChanged(new PropertyChangedEventArgs(propertyName));
    }

    [NotifyPropertyChangedInvocator]
    protected void RaisePropertyChangedCore([CallerMemberName] string propertyName = null)
    {
        OnPropertyChanged(propertyName);
    }

    protected virtual void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        var handler = PropertyChanged;
        handler?.Invoke(this, e);
    }

    /// <summary>
    /// Вызывается когда значение свойства меняется методом <see cref="SetValue{T}(ref T,T,string)"/>
    /// </summary>
    protected virtual void OnPropertyChanged(string propertyName, object oldValue, object newValue)
    {

    }

    /// <summary>
    /// Устанавливает новое значение свойства, если оно отличается от текущего.
    /// Затем вызывает методы <see cref="OnPropertyChanged(string, object, object)"/> и <see cref="RaisePropertyChanged"/>
    /// </summary>
    [NotifyPropertyChangedInvocator]
    protected bool SetValue<T>(ref T field, T value, [CallerMemberName] string propertyName = null) => SetValue(ref field, value, false, propertyName);

    /// <summary>
    /// Устанавливает новое значение свойства, если оно отличается от текущего.
    /// Затем вызывает методы <see cref="OnPropertyChanged(string, object, object)"/> и <see cref="RaisePropertyChanged"/>
    /// </summary>
    protected bool SetValue<T>(ref T field, T value, bool anywayRaisePropertyChanged, [CallerMemberName] string propertyName = null)
    {
        var oldValue = field;

        if (Equals(oldValue, value))
        {
            if (anywayRaisePropertyChanged)
            {
                OnPropertyChanged(propertyName, oldValue, value);
                RaisePropertyChangedCore(propertyName);
            }
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName, oldValue, value);
        RaisePropertyChangedCore(propertyName);
        return true;
    }

    #endregion // INotifyPropertyChanged implementation

    #region IDisposable implementation

    public void Dispose()
    {
        IsDisposed = true;
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
    }

    #endregion
}