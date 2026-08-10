using System.Collections.ObjectModel;
using System.Windows.Threading;
using SharpShark.App.Capture;
using SharpShark.App.Parsing;
using SharpShark.Domain.Capture;
using SharpShark.UI.Common.Mvvm;

namespace SharpShark.UI.ViewModels;

/// <summary>
/// 메인 윈도우 전체를 움직이는 뷰모델 (WF-01).
/// </summary>
public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private readonly CaptureOrchestrator _orchestrator;
    private readonly ProtocolTreeBuilder _treeBuilder;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _elapsedTimer;

    private string? _selectedInterface;
    private PacketRowViewModel? _selectedPacket;
    private CaptureState _state = CaptureState.Idle;
    private bool _autoScroll = true;
    private string _statusMessage = "인터페이스를 선택하고 캡처를 시작한다";
    private TimeSpan _elapsed;

    /// <summary>캡처 중 발생한 오류를 뷰에 알린다 (NFR-011, WF-03).</summary>
    public event EventHandler<string>? ErrorOccurred;

    /// <summary>새 패킷이 목록에 붙었을 때. 뷰가 자동 스크롤에 쓴다 (FR-022).</summary>
    public event EventHandler? PacketsAppended;

    public ObservableCollection<string> Interfaces { get; } = [];
    public ObservableCollection<PacketRowViewModel> Packets { get; } = [];
    public ObservableCollection<ProtocolNodeViewModel> ProtocolTree { get; } = [];

    public MainViewModel(
        CaptureOrchestrator orchestrator,
        ProtocolTreeBuilder treeBuilder,
        Dispatcher dispatcher)
    {
        _orchestrator = orchestrator;
        _treeBuilder = treeBuilder;
        _dispatcher = dispatcher;

        _orchestrator.BatchReady += OnBatchReady;

        StartCommand = new RelayCommand(Start, () => CanStart);
        StopCommand = new RelayCommand(Stop, () => CanStop);
        PauseResumeCommand = new RelayCommand(PauseOrResume, () => CanPauseOrResume);
        ClearCommand = new RelayCommand(Clear, () => CanClear);
        RefreshInterfacesCommand = new RelayCommand(RefreshInterfaces, () => !IsCapturing);
        RestartCommand = new RelayCommand(Restart, () => CanStart || CanStop);

        // 상태 표시줄의 Elapsed를 1초마다 갱신한다.
        // 패킷 배치와 무관하게 흘러야 하므로 별도 타이머를 쓴다.
        _elapsedTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _elapsedTimer.Tick += (_, _) => UpdateElapsed();

        RefreshInterfaces();
    }

    // --- 명령 ---

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand PauseResumeCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand RefreshInterfacesCommand { get; }
    public RelayCommand RestartCommand { get; }

    /// <summary>Clear 전에 사용자 확인을 받는다 (FR-013). 뷰가 주입한다.</summary>
    public Func<bool>? ConfirmClear { get; set; }

    // --- 상태 ---

    public CaptureState State
    {
        get => _state;
        private set
        {
            if (!SetProperty(ref _state, value)) return;

            OnPropertyChanged(nameof(IsCapturing));
            OnPropertyChanged(nameof(IsPaused));
            OnPropertyChanged(nameof(StateText));
            RelayCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsCapturing => State is CaptureState.Capturing or CaptureState.Paused;
    public bool IsPaused => State == CaptureState.Paused;

    public string StateText => State switch
    {
        CaptureState.Idle => "Idle",
        CaptureState.Capturing => "Capturing",
        CaptureState.Paused => "Paused",
        CaptureState.Stopped => "Stopped",
        _ => State.ToString()
    };

    public string? SelectedInterface
    {
        get => _selectedInterface;
        set
        {
            if (SetProperty(ref _selectedInterface, value))
                RelayCommand.RaiseCanExecuteChanged();
        }
    }

    public PacketRowViewModel? SelectedPacket
    {
        get => _selectedPacket;
        set
        {
            if (SetProperty(ref _selectedPacket, value))
                ShowProtocolTree(value);
        }
    }

    public bool AutoScroll
    {
        get => _autoScroll;
        set => SetProperty(ref _autoScroll, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public TimeSpan Elapsed
    {
        get => _elapsed;
        private set
        {
            if (SetProperty(ref _elapsed, value))
                OnPropertyChanged(nameof(ElapsedText));
        }
    }

    public string ElapsedText => Elapsed.ToString(@"hh\:mm\:ss");

    public int PacketCount => Packets.Count;
    public int DroppedCount => _orchestrator.CurrentSession?.DroppedPacketCount ?? 0;

    private bool CanStart => !IsCapturing && !string.IsNullOrWhiteSpace(SelectedInterface);
    private bool CanStop => IsCapturing;
    private bool CanPauseOrResume => IsCapturing;
    private bool CanClear => !IsCapturing && Packets.Count > 0;

    // --- 동작 ---

    public void RefreshInterfaces()
    {
        var previous = SelectedInterface;

        Interfaces.Clear();
        try
        {
            foreach (var name in _orchestrator.GetInterfaces())
                Interfaces.Add(name);
        }
        catch (Exception ex)
        {
            // Npcap이 없으면 여기서 터진다 (WF-03, NFR-011)
            RaiseError(
                "네트워크 인터페이스 목록을 읽을 수 없다.\n\n" +
                "Npcap이 설치되어 있는지 확인한다 (https://npcap.com).\n" +
                "설치 후에도 같은 오류가 나면 관리자 권한으로 실행했는지 확인한다.\n\n" +
                $"원인: {ex.Message}");
            return;
        }

        if (Interfaces.Count == 0)
        {
            StatusMessage = "사용 가능한 인터페이스가 없다. Npcap 설치와 관리자 권한을 확인한다.";
            return;
        }

        // 목록의 첫 항목은 보통 WAN Miniport 같은 의사 어댑터라 아무것도 잡히지 않는다
        SelectedInterface = previous is not null && Interfaces.Contains(previous)
            ? previous
            : InterfaceSelector.PickDefault(Interfaces);

        StatusMessage = $"인터페이스 {Interfaces.Count}개를 찾았다";
    }

    private void Start()
    {
        if (!CanStart) return;

        try
        {
            _orchestrator.StartCapture(SelectedInterface!);
        }
        catch (Exception ex)
        {
            RaiseError(
                $"캡처를 시작할 수 없다: {SelectedInterface}\n\n" +
                "관리자 권한으로 실행했는지, 인터페이스가 활성 상태인지 확인한다.\n\n" +
                $"원인: {ex.Message}");
            return;
        }

        Packets.Clear();
        ProtocolTree.Clear();
        OnPropertyChanged(nameof(PacketCount));

        State = CaptureState.Capturing;
        Elapsed = TimeSpan.Zero;
        _elapsedTimer.Start();
        StatusMessage = $"{SelectedInterface} 에서 캡처 중";
    }

    private void Stop()
    {
        if (!CanStop) return;

        _orchestrator.StopCapture();
        _elapsedTimer.Stop();

        State = CaptureState.Stopped;
        StatusMessage = $"캡처 정지 — 패킷 {Packets.Count:N0}건, 폐기 {DroppedCount:N0}건";
        OnPropertyChanged(nameof(DroppedCount));
    }

    private void PauseOrResume()
    {
        if (!CanPauseOrResume) return;

        if (IsPaused)
        {
            _orchestrator.ResumeCapture();
            State = CaptureState.Capturing;
            _elapsedTimer.Start();
            StatusMessage = "재개됨";
        }
        else
        {
            _orchestrator.PauseCapture();
            State = CaptureState.Paused;
            _elapsedTimer.Stop();
            StatusMessage = "일시정지 — 이 동안 도착한 패킷은 저장되지 않는다";
        }
    }

    private void Clear()
    {
        if (!CanClear) return;

        // 실수로 날리는 일을 막는다 (FR-013, WF-04)
        if (ConfirmClear is not null && !ConfirmClear()) return;

        _orchestrator.ClearSession();
        Packets.Clear();
        ProtocolTree.Clear();
        SelectedPacket = null;

        State = CaptureState.Idle;
        Elapsed = TimeSpan.Zero;
        OnPropertyChanged(nameof(PacketCount));
        OnPropertyChanged(nameof(DroppedCount));
        StatusMessage = "세션을 초기화했다";
    }

    /// <summary>정지 후 같은 인터페이스로 새 캡처를 시작한다 (Ctrl+R).</summary>
    private void Restart()
    {
        if (IsCapturing) Stop();
        Start();
    }

    // --- 패킷 수신 ---

    /// <remarks>
    /// <b>Timer 스레드에서 불린다.</b> 파싱은 여기서 끝내고, UI 스레드에는
    /// 완성된 행만 넘긴다. 파싱까지 UI 스레드에서 하면 1,000 pps에서 화면이 멈춘다 (NFR-002).
    /// </remarks>
    private void OnBatchReady(object? sender, IReadOnlyList<CapturedPacket> batch)
    {
        var rows = new List<PacketRowViewModel>(batch.Count);

        foreach (var packet in batch)
        {
            var tree = _treeBuilder.Build(packet);
            rows.Add(new PacketRowViewModel(packet, PacketSummarizer.Summarize(tree), tree));
        }

        _dispatcher.BeginInvoke(() => AppendRows(rows));
    }

    private void AppendRows(List<PacketRowViewModel> rows)
    {
        // 세션에도 담아 통계를 유지한다
        if (_orchestrator.CurrentSession is { State: not CaptureState.Stopped } session)
            session.AddBatch(rows.Select(r => r.Packet));

        foreach (var row in rows)
            Packets.Add(row);

        OnPropertyChanged(nameof(PacketCount));
        OnPropertyChanged(nameof(DroppedCount));
        PacketsAppended?.Invoke(this, EventArgs.Empty);
    }

    private void ShowProtocolTree(PacketRowViewModel? row)
    {
        ProtocolTree.Clear();
        if (row is null) return;

        ProtocolTree.Add(ProtocolNodeViewModel.Frame(row.Number, row.Length));
        foreach (var node in row.ProtocolTree)
            ProtocolTree.Add(ProtocolNodeViewModel.FromProtocol(node));
    }

    private void UpdateElapsed()
    {
        if (_orchestrator.CurrentSession is { } session)
            Elapsed = DateTime.UtcNow - session.StartedAt;
    }

    private void RaiseError(string message)
    {
        StatusMessage = "오류가 발생했다";
        ErrorOccurred?.Invoke(this, message);
    }

    public void Dispose()
    {
        _elapsedTimer.Stop();
        _orchestrator.BatchReady -= OnBatchReady;
        _orchestrator.Dispose();
    }
}
