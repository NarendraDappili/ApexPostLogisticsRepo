using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ApexPost.Branch.Mvvm;

/// <summary>The app's own INotifyPropertyChanged base class: tells the bindings when a property has a new value.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Stores <paramref name="value"/> and raises PropertyChanged, but only if it is different. The compiler fills in
    /// the property's name. Returns whether it changed, so a setter can also update what depends on it.
    /// </summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
