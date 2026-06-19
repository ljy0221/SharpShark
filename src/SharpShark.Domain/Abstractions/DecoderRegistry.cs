using SharpShark.Domain.Protocols;

namespace SharpShark.Domain.Abstractions;

/// <summary>등록된 디코더 중 적합한 것을 찾아 반환하는 레지스트리</summary>
public sealed class DecoderRegistry
{
    private readonly IReadOnlyList<IProtocolDecoder> _decoders;

    public DecoderRegistry(IEnumerable<IProtocolDecoder> decoders)
    {
        _decoders = decoders.ToList();
    }

    public IProtocolDecoder? FindDecoder(byte[] data, int offset, string? hint)
        => _decoders.FirstOrDefault(d => d.CanDecode(data, offset, hint));
}