using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SharpShark.UI.ViewModels;

namespace SharpShark.UI;

/// <summary>
/// 메인 윈도우 (WF-01).
///
/// 코드비하인드에는 <b>순수 뷰 동작만</b> 둔다 — 스크롤 위치, 모달 표시.
/// 판단이 필요한 로직은 전부 <see cref="MainViewModel"/>에 있다.
/// </summary>
public partial class MainWindow : Window
{
    private MainViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Closed += OnClosed;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PacketsAppended -= OnPacketsAppended;
            _viewModel.ErrorOccurred -= OnErrorOccurred;
            _viewModel.ConfirmClear = null;
        }

        _viewModel = e.NewValue as MainViewModel;
        if (_viewModel is null) return;

        _viewModel.PacketsAppended += OnPacketsAppended;
        _viewModel.ErrorOccurred += OnErrorOccurred;
        _viewModel.ConfirmClear = ConfirmClear;
    }

    /// <summary>자동 스크롤 (FR-022).</summary>
    /// <remarks>
    /// ScrollIntoView는 뷰 조작이라 뷰모델이 아니라 여기 있어야 한다.
    /// 배치당 한 번만 불리므로(초당 약 10회) 가상화된 목록에서도 부담이 없다.
    /// </remarks>
    private void OnPacketsAppended(object? sender, EventArgs e)
    {
        if (_viewModel is not { AutoScroll: true }) return;
        if (PacketGrid.Items.Count == 0) return;

        PacketGrid.ScrollIntoView(PacketGrid.Items[^1]!);
    }

    private void OnErrorOccurred(object? sender, string message)
        => MessageBox.Show(this, message, "SharpShark", MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>세션 초기화 확인 (FR-013, WF-04).</summary>
    private bool ConfirmClear()
        => MessageBox.Show(
            this,
            "캡처된 패킷을 모두 지운다. 되돌릴 수 없다.\n\n계속하겠는가?",
            "세션 초기화",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning,
            MessageBoxResult.Cancel) == MessageBoxResult.OK;

    private void OnExitClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>단축키 도움말 (WF-05).</summary>
    private void OnShortcutsClick(object sender, RoutedEventArgs e)
        => MessageBox.Show(
            this,
            """
            Ctrl+E    캡처 시작
            Ctrl+X    캡처 정지
            Ctrl+P    일시정지 / 재개
            Ctrl+R    재시작 (정지 후 새 캡처)
            F5        인터페이스 목록 갱신
            F1        이 도움말
            """,
            "키보드 단축키",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

    private void OnAboutClick(object sender, RoutedEventArgs e)
        => MessageBox.Show(
            this,
            "SharpShark — C#/WPF 네트워크 패킷 분석기\nPhase 1 (MVP)",
            "About",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

    private void OnClosed(object? sender, EventArgs e) => _viewModel?.Dispose();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.F1)
        {
            OnShortcutsClick(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }
}
