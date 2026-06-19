using SharpPcap;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Capture;

namespace SharpShark.Infra.Capture;

/// <summary>SharpPcap을 통해 실제 패킷을 캡처하는 서비스</summary>
public sealed class SharpPcapCaptureService : ICaptureService, IDisposable
{
    private ILiveDevice? _device;
    private int _packetNumber;

    public event EventHandler<CapturedPacket>? PacketCaptured;
    public bool IsCapturing { get; private set; }

    public void Start(string interfaceName)
    {
        _device = CaptureDeviceList.Instance
            .FirstOrDefault(d => d.Description == interfaceName)
            ?? throw new InvalidOperationException($"인터페이스를 찾을 수 없습니다: {interfaceName}");

        _device.OnPacketArrival += OnPacketArrival;
        _device.Open(DeviceModes.Promiscuous);
        _device.StartCapture();
        IsCapturing = true;
    }

    public void Stop()
    {
        if (_device is null || !IsCapturing) return;

        _device.StopCapture();
        _device.OnPacketArrival -= OnPacketArrival;
        _device.Close();
        IsCapturing = false;
    }

    private void OnPacketArrival(object sender, PacketCapture e)
    {
        var raw = e.GetPacket();
        var packet = new CapturedPacket
        {
            Number = Interlocked.Increment(ref _packetNumber),
            CapturedAt = DateTime.UtcNow,
            RawData = raw.Data.ToArray()
        };
        PacketCaptured?.Invoke(this, packet);
    }

    public void Dispose() => Stop();
}