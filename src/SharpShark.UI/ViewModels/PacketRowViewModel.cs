using SharpShark.Domain.Capture;
using SharpShark.Domain.Protocols;

namespace SharpShark.UI.ViewModels;

/// <summary>
/// 패킷 목록 DataGrid의 한 줄.
/// </summary>
/// <remarks>
/// 불변이며 INotifyPropertyChanged를 구현하지 않는다.
/// 캡처된 패킷은 나중에 바뀌지 않고, 수만 개가 만들어지므로
/// 줄마다 이벤트 구독을 달면 메모리와 GC 압력이 커진다 (NFR-001).
/// </remarks>
public sealed class PacketRowViewModel(
    CapturedPacket packet,
    PacketSummary summary,
    IReadOnlyList<ProtocolNode> protocolTree)
{
    public CapturedPacket Packet { get; } = packet;

    /// <summary>선택 시 프로토콜 트리에 그대로 쓰려고 파싱 결과를 들고 있는다.</summary>
    public IReadOnlyList<ProtocolNode> ProtocolTree { get; } = protocolTree;

    public int Number => Packet.Number;

    /// <summary>캡처 시작 기준 상대 시간. 와이어프레임 명세: 초.마이크로초</summary>
    public string Time => Packet.RelativeTime.TotalSeconds.ToString("F6");

    public string Source { get; } = summary.Source;
    public string Destination { get; } = summary.Destination;
    public string Protocol { get; } = summary.ProtocolName;
    public int Length => Packet.Length;
    public string Info { get; } = summary.Info;

    public bool IsMalformed { get; } = protocolTree.Any(n => n.IsMalformed);
}
