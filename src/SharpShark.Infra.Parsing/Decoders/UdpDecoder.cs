using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>UDP 데이터그램을 파싱하는 디코더</summary>
public sealed class UdpDecoder : IProtocolDecoder
{
    private const int MinimumFrameLength =
        PacketParser.EthernetHeader + PacketParser.IPv4MinHeader + PacketParser.UdpHeader;

    public string ProtocolName => "UDP";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint == "UDP";

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
        => PacketParser.Decode<UdpPacket>(data, ProtocolName, MinimumFrameLength, udp => new ProtocolNode
        {
            Name = "User Datagram Protocol",
            Summary = $"Src Port: {udp.SourcePort}, " +
                      $"Dst Port: {udp.DestinationPort}",
            Fields =
            [
                new ProtocolField("Source Port", udp.SourcePort.ToString()),
                new ProtocolField("Destination Port", udp.DestinationPort.ToString()),
                new ProtocolField("Length", udp.Length.ToString()),
            ],
            Children = []
        });
}
