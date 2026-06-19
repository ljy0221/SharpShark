using SharpShark.Domain.Capture;

namespace SharpShark.Domain.Abstractions;

/// <summary>패킷 캡처 기능의 추상화 -- 실제 구현은 Infra.Capture에 존재</summary>

public interface ICaptureService
{
    event EventHandler<CapturedPacket> PacketCaptured;
    bool IsCapturing { get; }
    void Start(string interfaceName);
    void Stop();
}