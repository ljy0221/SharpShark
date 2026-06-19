namespace SharpShark.Domain.Capture;

/// <summary>한 번의 캡처 작업 전체를 표현하는 세션 객체</summary>
public sealed class CaptureSession
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime StartedAt { get; } = DateTime.UtcNow;
    public DateTime? StoppedAt { get; private set; }
    public string InterfaceName { get; }
    public CaptureState State { get; private set; } = CaptureState.Idle;

    // 실제 패킷 데이터를 저장하는 리스트
    private readonly List<CapturedPacket> _packets = [];
    // 외부 접근을 위한 읽기 전용 리스트
    public IReadOnlyList<CapturedPacket> Packets => _packets;
    // 패킷 여러 개를 묶어서 관리하는 컨텍스트
    public CaptureSession(string interfaceName)
    {
        InterfaceName = interfaceName;
    }
    // 패킷 여러개를 한번에 추가하는 메서드
    public void AddBatch(IEnumerable<CapturedPacket> batch)
    {
        _packets.AddRange(batch);
    }
    // 패킷 수집을 중단하는 메서드
    public void Stop()
    {
        State = CaptureState.Stopped;
        StoppedAt = DateTime.UtcNow;
    }
    // 저장된 패킷을 초기화하는 메서드
    public void Clear()
    {
        _packets.Clear();
    }
}