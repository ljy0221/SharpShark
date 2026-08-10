using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>ICMP 메시지를 파싱하는 디코더</summary>
public sealed class IcmpDecoder : IProtocolDecoder
{
    private const int MinimumFrameLength =
        PacketParser.EthernetHeader + PacketParser.IPv4MinHeader + PacketParser.IcmpMinHeader;

    public string ProtocolName => "ICMP";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint == "ICMP";

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
        => PacketParser.Decode<IcmpV4Packet>(data, ProtocolName, MinimumFrameLength, icmp => new ProtocolNode
        {
            Name = "Internet Control Message Protocol",
            Summary = $"Type: {icmp.TypeCode}",
            Fields =
            [
                new ProtocolField("Type/Code", icmp.TypeCode.ToString()),
                new ProtocolField("Identifier", icmp.Id.ToString()),
                new ProtocolField("Sequence", icmp.Sequence.ToString()),
                new ProtocolField("Checksum", $"0x{icmp.Checksum:X4}"),
            ],
            Children = []
        });
}
