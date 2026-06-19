using SharpShark.Domain.Capture;
using SharpShark.Domain.Protocols;
using SharpShark.Domain.Abstractions;

namespace SharpShark.Application.Parsing;

///<summary>
/// CapturedPacket의 RawData를 받아 프로토콜 트리를 구성
///</summary>
public sealed class ProtocolTreeBuilder
{
    private readonly DecoderRegistry _registry;

    public ProtocolTreeBuilder(DecoderRegistry registry)
    {
        _registry = registry;
    }

    public IReadOnlyList<ProtocolNode> Build(CapturedPacket packet)
    {
        var nodes = new List<ProtocolNode>();
        var data = packet.RawData;
        string? hint = null;

        // 힌트를 따라 디코더 체인을 순차적으로 실행
        while(true)
        {
            var decoder = _registry.FindDecoder(data, 0, hint);
            if (decoder is null) break;

            var node = decoder.Decode(data, 0, hint);
            nodes.Add(node);

            hint = node.NextHint;
            if (hint is null) break;
        }

        return nodes;
    }
}