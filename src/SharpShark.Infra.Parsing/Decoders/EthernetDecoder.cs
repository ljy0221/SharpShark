using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>Ethernet 프레임을 파싱하는 디코더</summary>
public sealed class EthernetDecoder : IProtocolDecoder
{
    public string ProtocolName => "Ethernet";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint is null;    // 최상위 계층으로 항상 첫 시도
    
    public ProtocolNode Decode(byte[] data, int offset, string? hint)
    {
        var packet = Packet.ParsePacket(LinkLayers.Ethernet, data);
        var eth = packet.Extract<EthernetPacket>();

        if (eth is null)
            return new ProtocolNode { Name = ProtocolName, IsMalformed = true };

        return new ProtocolNode
        {
            Name = "Ethernet",
            Summary = $"Src: {eth.SourceHardwareAddress}, " +
            $"Dst: {eth.DestinationHardwareAddress}",
            Fields = [
                new ProtocolField("Source", eth.SourceHardwareAddress.ToString()),
                new ProtocolField("Destination", eth.DestinationHardwareAddress.ToString()),
                new ProtocolField("EtherType", eth.Type.ToString()),
                ],
            Children = [],
            NextHint = eth.Type switch
            {
                EthernetType.IPv4 => "IPv4",
                EthernetType.IPv6 => "IPv6",
                EthernetType.Arp => "ARP",
                _ => null
            }
        };
    }
}
