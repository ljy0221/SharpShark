using System.Globalization;
using System.Windows.Data;

namespace SharpShark.UI.Common.Converters;

/// <summary>
/// bool을 뒤집는다. "캡처 중이 아닐 때만 활성" 같은 바인딩에 쓴다.
/// </summary>
public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : Binding.DoNothing;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b ? !b : Binding.DoNothing;
}
