using System.Collections.ObjectModel;

namespace SharpShark.Domain.Capture;

/// <summary>
/// 한 번의 캡처 작업 전체를 표현하는 세션 객체.
///
/// 상태 전이 규칙은 <see cref="CaptureState"/> 주석 참고.
/// 스레드 안전하지 않다 — UI 스레드에서만 다룬다 (07_interfaces.md IF-06).
/// 캡처 스레드에서 넘어온 패킷은 PacketBatchQueue가 UI 스레드로 마샬링한 뒤 들어온다.
/// </summary>
public sealed class CaptureSession
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime StartedAt { get; } = DateTime.UtcNow;
    public DateTime? StoppedAt { get; private set; }
    public string InterfaceName { get; }
    public CaptureState State { get; private set; } = CaptureState.Idle;

    /// <summary>세션이 지금까지 받아들인 패킷 수. Clear로 초기화된다.</summary>
    public int TotalPacketCount { get; private set; }

    /// <summary>큐가 가득 차서 버려진 패킷 수 (백프레셔).</summary>
    public int DroppedPacketCount { get; private set; }

    // 실제 패킷 데이터를 저장하는 리스트
    private readonly List<CapturedPacket> _packets = [];
    // 외부 접근을 위한 읽기 전용 뷰.
    // _packets를 그대로 넘기면 IReadOnlyList로 받아도 List로 되캐스팅해 조작할 수 있다.
    // 래퍼는 한 번만 만들어 재사용한다 (AddBatch/Clear는 원본을 통하므로 뷰에 그대로 반영된다).
    private readonly ReadOnlyCollection<CapturedPacket> _packetsView;
    public IReadOnlyList<CapturedPacket> Packets => _packetsView;

    public CaptureSession(string interfaceName)
    {
        InterfaceName = interfaceName;
        _packetsView = _packets.AsReadOnly();
    }

    /// <summary>수집을 시작하거나 일시정지에서 재개한다.</summary>
    /// <exception cref="InvalidOperationException">이미 정지된 세션인 경우 (FR-011)</exception>
    public void MarkCapturing()
    {
        if (State == CaptureState.Stopped)
            throw new InvalidOperationException(
                "정지된 세션은 재개할 수 없다. 새 캡처는 새 세션으로 시작한다.");

        State = CaptureState.Capturing;
    }

    /// <summary>패킷 수신을 일시적으로 멈춘다 (FR-012).</summary>
    /// <exception cref="InvalidOperationException">캡처 중이 아닌 경우</exception>
    public void MarkPaused()
    {
        if (State != CaptureState.Capturing)
            throw new InvalidOperationException(
                $"캡처 중일 때만 일시정지할 수 있다. 현재 상태: {State}");

        State = CaptureState.Paused;
    }

    /// <summary>캡처를 끝낸다. 이미 정지된 세션에 다시 호출해도 안전하다(멱등).</summary>
    public void MarkStopped()
    {
        if (State == CaptureState.Stopped) return;

        State = CaptureState.Stopped;
        StoppedAt = DateTime.UtcNow;
    }

    /// <summary>배치 단위로 패킷을 받아들인다.</summary>
    /// <exception cref="InvalidOperationException">정지된 세션인 경우</exception>
    public void AddBatch(IEnumerable<CapturedPacket> batch)
    {
        if (State == CaptureState.Stopped)
            throw new InvalidOperationException("정지된 세션에는 패킷을 추가할 수 없다.");

        var before = _packets.Count;
        _packets.AddRange(batch);
        TotalPacketCount += _packets.Count - before;
    }

    /// <summary>누적된 패킷을 비운다 (FR-013).</summary>
    /// <exception cref="InvalidOperationException">캡처 중인 경우</exception>
    public void Clear()
    {
        if (State == CaptureState.Capturing)
            throw new InvalidOperationException(
                "캡처 중에는 세션을 초기화할 수 없다. 먼저 정지하거나 일시정지한다.");

        _packets.Clear();
        TotalPacketCount = 0;
        DroppedPacketCount = 0;
    }

    /// <summary>큐 백프레셔로 폐기된 패킷 수를 더한다.</summary>
    public void IncrementDropped(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        DroppedPacketCount += count;
    }
}
