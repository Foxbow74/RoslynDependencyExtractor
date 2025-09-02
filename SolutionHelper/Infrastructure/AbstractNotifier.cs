using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace SolutionHelper.Infrastructure;

public abstract class AbstractNotifier :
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
    protected void RaisePropertyChanged([CallerMemberName] string propertyName = null)
    {
        OnPropertyChanged(propertyName);
    }

    public void RaiseRaisePropertyChanged(string propertyName)
    {
        OnPropertyChanged(propertyName);
    }

    public void RaiseRaisePropertyChangedAll()
    {
        OnPropertyChangedAll();
    }

    protected virtual void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        var handler = PropertyChanged;
        handler?.Invoke(this, e);
    }

    protected virtual void OnPropertyChangedAll()
    {
        foreach (var propertyInfo in GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            OnPropertyChanged(new PropertyChangedEventArgs(propertyInfo.Name));
        }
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
    protected bool SetValue<T>(ref T field, T value, string propertyName, bool anywayRaisePropertyChanged) => SetValue(ref field, value, anywayRaisePropertyChanged, propertyName);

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
                RaisePropertyChanged(propertyName);
            }
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName, oldValue, value);
        RaisePropertyChanged(propertyName);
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