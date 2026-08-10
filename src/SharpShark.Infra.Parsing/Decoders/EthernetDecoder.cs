using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>Ethernet 프레임을 파싱하는 디코더</summary>
public sealed class EthernetDecoder : IProtocolDecoder
{
    private const int MinimumFrameLength = PacketParser.EthernetHeader;

    public string ProtocolName => "Ethernet";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint is null;    // 최상위 계층으로 항상 첫 시도

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
        => PacketParser.Decode<EthernetPacket>(data, ProtocolName, MinimumFrameLength, eth => new ProtocolNode
        {
            Name = "Ethernet",
            Summary = $"Src: {eth.SourceHardwareAddress}, " +
                      $"Dst: {eth.DestinationHardwareAddress}",
            Fields =
            [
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
        });
}
