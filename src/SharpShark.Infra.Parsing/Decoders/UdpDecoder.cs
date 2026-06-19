using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>UDP 데이터그램을 파싱하는 디코더</summary>
public sealed class UdpDecoder : IProtocolDecoder
{
    public string ProtocolName => "UDP";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint == "UDP";

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
    {
        var packet = Packet.ParsePacket(LinkLayers.Ethernet, data);
        var udp = packet.Extract<UdpPacket>();

        if (udp is null)
            return new ProtocolNode { Name = ProtocolName, IsMalformed = true };

        return new ProtocolNode
        {
            Name = "User Datagram Protocol",
            Summary = $"Src Port: {udp.SourcePort}, " +
            $"Dst Port: {udp.DestinationPort}",
            Fields = [
                new ProtocolField("Source Port", udp.SourcePort.ToString()),
                new ProtocolField("Destination Port", udp.DestinationPort.ToString()),
                new ProtocolField("Length", udp.Length.ToString()),
                ],
            Children = []
        };
    }
}
