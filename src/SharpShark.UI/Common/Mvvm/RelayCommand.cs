using System.Windows.Input;

namespace SharpShark.UI.Common.Mvvm;

/// <summary>
/// 델리게이트 두 개로 만드는 ICommand.
/// </summary>
/// <remarks>
/// CanExecuteChanged를 CommandManager.RequerySuggested에 연결해두면
/// WPF가 UI 이벤트 후마다 알아서 버튼 활성 상태를 다시 물어본다.
/// 뷰모델이 상태를 바꿀 때마다 직접 Raise를 부르지 않아도 되지만,
/// 캡처 스레드 등 UI 이벤트 없이 상태가 바뀌는 경우에는
/// <see cref="RaiseCanExecuteChanged"/>를 명시적으로 불러야 한다.
/// </remarks>
public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    private readonly Action _execute = execute ?? throw new ArgumentNullException(nameof(execute));

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();

    public static void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}
