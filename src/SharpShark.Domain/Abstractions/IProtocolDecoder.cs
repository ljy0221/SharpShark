using SharpShark.Domain.Protocols;

namespace SharpShark.Domain.Abstractions;

/// <summary>프로토콜 디코더의 추상화 -- 새 프로토콜 추가 시 인터페이스 구현</summary>
public interface IProtocolDecoder
{
    string ProtocolName { get; }
    bool CanDecode(byte[] data, int offset, string? hint);
    ProtocolNode Decode(byte[] data, int offset, string? hint);
}