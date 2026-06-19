namespace SharpShark.Domain.Capture;

/**
 * @brief 캡처된 패킷을 나타내는 레코드
 */
public sealed record CapturedPacket
{
    public int Number { get; init; }
    public TimeSpan RelativeTime { get; init; }
    public DateTime CapturedAt { get; init; }
    public byte[] RawData { get; init; } = [];
    public int Length => RawData.Length;
}