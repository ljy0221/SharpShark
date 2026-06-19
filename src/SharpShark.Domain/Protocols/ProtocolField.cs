namespace SharpShark.Domain.Protocols;

/// <summary>프로토콜 트리에서 단일 필드 하나를 표현하는 객체</summary>
public sealed record ProtocolField(string Name, string Value, string? Description = null);