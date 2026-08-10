namespace SharpShark.Domain.Capture;

/// <summary>
/// 패킷 목록의 한 줄에 보여줄 요약 (IF-04).
/// 프로토콜 트리 전체를 UI가 다시 훑지 않도록 미리 뽑아둔다.
/// </summary>
public sealed record PacketSummary(
    string Source,
    string Destination,
    string ProtocolName,
    string Info);
