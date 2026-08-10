using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Capture;

namespace SharpShark.App.Capture;

/// <summary>
/// 캡처 서비스·배치 큐·세션을 하나로 엮는 조율자 (IF-09).
///
/// 이 클래스가 없으면 UI가 세 조각을 직접 붙여야 하고, 그러면
/// "캡처를 멈출 때 큐를 비워야 한다" 같은 규칙이 UI 코드에 흩어진다.
/// </summary>
public sealed class CaptureOrchestrator : IDisposable
{
    private readonly ICaptureService _captureService;
    private readonly PacketBatchQueue _queue;
    private readonly INetworkInterfaceProvider _interfaceProvider;
    private bool _disposed;

    public CaptureSession? CurrentSession { get; private set; }

    public event EventHandler<CaptureSession>? SessionStarted;
    public event EventHandler<CaptureSession>? SessionStopped;

    /// <summary>
    /// 배치가 준비됐을 때 발생. <b>Timer 스레드에서 온다</b> — UI는 Dispatcher로 마샬링한다.
    /// 세션에 실제로 담는 것은 구독자 책임이다 (CaptureSession은 UI 스레드 전용).
    /// </summary>
    public event EventHandler<IReadOnlyList<CapturedPacket>>? BatchReady;

    public CaptureOrchestrator(
        ICaptureService captureService,
        PacketBatchQueue queue,
        INetworkInterfaceProvider interfaceProvider)
    {
        _captureService = captureService;
        _queue = queue;
        _interfaceProvider = interfaceProvider;

        _captureService.PacketCaptured += OnPacketCaptured;
        _queue.BatchReady += OnBatchReady;
    }

    public IReadOnlyList<string> GetInterfaces() => _interfaceProvider.GetAvailableInterfaces();

    /// <summary>새 세션을 열고 캡처를 시작한다.</summary>
    /// <exception cref="InvalidOperationException">이미 캡처 중인 경우</exception>
    public void StartCapture(string interfaceName)
    {
        if (CurrentSession is { State: CaptureState.Capturing or CaptureState.Paused })
            throw new InvalidOperationException("이미 캡처 중이다. 먼저 정지한다.");

        // 정지된 세션은 재개할 수 없으므로 항상 새로 만든다 (FR-011)
        var session = new CaptureSession(interfaceName);
        session.MarkCapturing();
        CurrentSession = session;

        _queue.Start();

        try
        {
            _captureService.Start(interfaceName);
        }
        catch
        {
            // 디바이스를 못 열었으면 방금 만든 세션을 되돌린다.
            // 그러지 않으면 "캡처 중"인데 패킷이 안 들어오는 상태로 남는다.
            _queue.Stop();
            session.MarkStopped();
            CurrentSession = null;
            throw;
        }

        SessionStarted?.Invoke(this, session);
    }

    /// <summary>패킷 수신을 일시정지한다 (FR-012).</summary>
    public void PauseCapture()
    {
        if (CurrentSession is not { State: CaptureState.Capturing }) return;

        _captureService.Pause();
        CurrentSession.MarkPaused();
    }

    public void ResumeCapture()
    {
        if (CurrentSession is not { State: CaptureState.Paused }) return;

        _captureService.Resume();
        CurrentSession.MarkCapturing();
    }

    /// <summary>캡처를 끝낸다. 멱등.</summary>
    public void StopCapture()
    {
        if (CurrentSession is null or { State: CaptureState.Stopped }) return;

        _captureService.Stop();

        // 순서가 중요하다: 큐에 남은 패킷을 먼저 흘려보낸 뒤 세션을 닫는다.
        // 반대로 하면 마지막 배치가 "정지된 세션에는 추가 불가" 예외를 맞는다.
        _queue.FlushNow();
        _queue.Stop();

        var session = CurrentSession;
        session.MarkStopped();

        SessionStopped?.Invoke(this, session);
    }

    /// <summary>세션에 쌓인 패킷을 비운다 (FR-013).</summary>
    /// <exception cref="InvalidOperationException">캡처 중인 경우</exception>
    public void ClearSession() => CurrentSession?.Clear();

    private void OnPacketCaptured(object? sender, CapturedPacket packet)
    {
        if (_queue.TryEnqueue(packet)) return;

        // 큐가 넘쳤다. 패킷은 버려졌고, 몇 개를 잃었는지만 남긴다.
        // DroppedPacketCount는 UI 스레드에서 읽히지만 여기서 쓰는 값이라
        // 정확한 동기화 없이 근사치로 다룬다 (표시 전용).
        CurrentSession?.IncrementDropped(1);
    }

    private void OnBatchReady(object? sender, IReadOnlyList<CapturedPacket> batch)
        => BatchReady?.Invoke(this, batch);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _captureService.PacketCaptured -= OnPacketCaptured;
        _queue.BatchReady -= OnBatchReady;

        StopCapture();
        _queue.Dispose();
        (_captureService as IDisposable)?.Dispose();
    }
}
