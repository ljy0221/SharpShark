using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>IPv4 헤더를 파싱하는 디코더</summary>
public sealed class IPv4Decoder : IProtocolDecoder
{
    public string ProtocolName => "IPv4";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint == "IPv4";

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
    {
        var packet = Packet.ParsePacket(LinkLayers.Ethernet, data);
        var ip = packet.Extract<IPv4Packet>();

        if (ip is null)
            return new ProtocolNode { Name = ProtocolName, IsMalformed = true };

        return new ProtocolNode
        {
            Name = "Internet Protocol v4",
            Summary = $"Src: {ip.SourceAddress}, Dst: {ip.DestinationAddress}",
            Fields =
            [
                new ProtocolField("Source", ip.SourceAddress.ToString()),
                new ProtocolField("Destination", ip.DestinationAddress.ToString()),
                new ProtocolField("TTL", ip.TimeToLive.ToString()),
                new ProtocolField("Protocol", ip.Protocol.ToString()),
            ],
            Children = [],
            NextHint = ip.Protocol switch
            {
                ProtocolType.Tcp => "TCP",
                ProtocolType.Udp => "UDP",
                ProtocolType.Icmp => "ICMP",
                _ => null
            }
        };
    }
}