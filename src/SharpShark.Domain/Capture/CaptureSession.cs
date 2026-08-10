using System.Collections.ObjectModel;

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
    // 외부 접근을 위한 읽기 전용 뷰.
    // _packets를 그대로 넘기면 IReadOnlyList로 받아도 List로 되캐스팅해 조작할 수 있다.
    // 래퍼는 한 번만 만들어 재사용한다 (AddBatch/Clear는 원본을 통하므로 뷰에 그대로 반영된다).
    private readonly ReadOnlyCollection<CapturedPacket> _packetsView;
    public IReadOnlyList<CapturedPacket> Packets => _packetsView;
    // 패킷 여러 개를 묶어서 관리하는 컨텍스트
    public CaptureSession(string interfaceName)
    {
        InterfaceName = interfaceName;
        _packetsView = _packets.AsReadOnly();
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