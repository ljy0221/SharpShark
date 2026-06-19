namespace SharpShark.Domain.Protocols;

/// <summary>프로토콜 트리의 노드 -- 한 계층(Ethernet, IP, TCP 등)을 표현</summary>
public sealed class ProtocolNode
{
    public string Name { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<ProtocolField> Fields { get; init; } = [];
    public IReadOnlyList<ProtocolNode> Children { get; init; } = [];
    public bool IsMalformed { get; init; }
    public Range RawDataRange { get; init; }
    public string? NextHint { get; init; }
}