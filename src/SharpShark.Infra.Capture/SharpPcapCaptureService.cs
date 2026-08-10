using SharpPcap;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Capture;

namespace SharpShark.Infra.Capture;

/// <summary>SharpPcap을 통해 실제 패킷을 캡처하는 서비스</summary>
public sealed class SharpPcapCaptureService : ICaptureService, IDisposable
{
    private ILiveDevice? _device;
    private int _packetNumber;
    private DateTime _startedAtUtc;

    // OnPacketArrival은 캡처 스레드에서 불린다. Start/Pause/Stop은 UI 스레드에서 불린다.
    // 두 스레드가 같이 읽는 값이므로 volatile로 가시성을 보장한다.
    private volatile bool _isPaused;

    public event EventHandler<CapturedPacket>? PacketCaptured;

    public bool IsCapturing { get; private set; }
    public bool IsPaused => _isPaused;

    public void Start(string interfaceName)
    {
        if (IsCapturing)
            throw new InvalidOperationException("이미 캡처 중이다. 먼저 Stop을 호출한다.");

        _device = CaptureDeviceList.Instance
            .FirstOrDefault(d => d.Description == interfaceName)
            ?? throw new InvalidOperationException($"인터페이스를 찾을 수 없습니다: {interfaceName}");

        _packetNumber = 0;
        _isPaused = false;
        _startedAtUtc = DateTime.UtcNow;

        _device.OnPacketArrival += OnPacketArrival;
        _device.Open(DeviceModes.Promiscuous);
        _device.StartCapture();
        IsCapturing = true;
    }

    /// <remarks>
    /// SharpPcap에는 일시정지 개념이 없다. 디바이스를 닫으면 재개 시 세션이 끊기므로,
    /// 디바이스는 열어둔 채 도착한 패킷을 버리는 방식으로 구현한다.
    /// FR-012가 요구하는 것은 "패킷 수신을 멈추는 것"이므로 일시정지 중 패킷은 유실된다.
    /// 화면만 멈추고 수집은 계속하는 동작이 아니다.
    /// </remarks>
    public void Pause() => _isPaused = true;

    public void Resume() => _isPaused = false;

    public void Stop()
    {
        if (_device is null || !IsCapturing) return;

        _device.StopCapture();
        _device.OnPacketArrival -= OnPacketArrival;
        _device.Close();

        IsCapturing = false;
        _isPaused = false;
    }

    private void OnPacketArrival(object sender, PacketCapture e)
    {
        if (_isPaused) return;

        var raw = e.GetPacket();
        var capturedAt = DateTime.UtcNow;

        PacketCaptured?.Invoke(this, new CapturedPacket
        {
            Number = Interlocked.Increment(ref _packetNumber),
            CapturedAt = capturedAt,
            RelativeTime = capturedAt - _startedAtUtc,
            RawData = raw.Data.ToArray()
        });
    }

    public void Dispose() => Stop();
}
