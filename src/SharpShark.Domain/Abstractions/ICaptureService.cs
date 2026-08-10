using SharpShark.Domain.Capture;

namespace SharpShark.Domain.Abstractions;

/// <summary>패킷 캡처 기능의 추상화 -- 실제 구현은 Infra.Capture에 존재</summary>
public interface ICaptureService
{
    /// <summary>패킷 한 건이 도착할 때마다 발생. <b>캡처 스레드</b>에서 호출된다.</summary>
    event EventHandler<CapturedPacket> PacketCaptured;

    /// <summary>디바이스가 열려 있는가. 일시정지 중에도 true다.</summary>
    bool IsCapturing { get; }

    /// <summary>일시정지 중인가 (FR-012).</summary>
    bool IsPaused { get; }

    void Start(string interfaceName);

    /// <summary>패킷 수신을 멈춘다. 디바이스는 열린 채로 둔다. 멱등.</summary>
    void Pause();

    /// <summary>일시정지를 해제한다. 멱등.</summary>
    void Resume();

    /// <summary>캡처를 끝내고 디바이스를 닫는다. 멱등.</summary>
    void Stop();
}
