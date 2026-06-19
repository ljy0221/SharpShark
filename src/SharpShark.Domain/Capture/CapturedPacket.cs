namespace SharpShark.Domain.Capture;

/// <summary>캡처된 패킷 한 건을 표현하는 불변 객체</summary>
public sealed record CapturedPacket
{
    public int Number { get; init; }
    public TimeSpan RelativeTime { get; init; }
    public DateTime CapturedAt { get; init; }
    public byte[] RawData { get; init; } = [];
    public int Length => RawData.Length;
}