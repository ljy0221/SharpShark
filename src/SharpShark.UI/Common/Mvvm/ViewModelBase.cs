using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SharpShark.UI.Common.Mvvm;

/// <summary>
/// INotifyPropertyChanged 보일러플레이트를 한 번만 쓰기 위한 기반 클래스.
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>
    /// 값이 실제로 바뀐 경우에만 알린다.
    /// </summary>
    /// <returns>값이 바뀌었으면 true</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
