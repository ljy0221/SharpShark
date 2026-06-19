using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>TCP 세그먼트를 파싱하는 디코더</summary>
public sealed class TcpDecoder : IProtocolDecoder
{
    public string ProtocolName => "TCP";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint == "TCP";

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
    {
        var packet = Packet.ParsePacket(LinkLayers.Ethernet, data);
        var tcp = packet.Extract<TcpPacket>();

        if (tcp is null)
            return new ProtocolNode { Name = ProtocolName, IsMalformed = true };

        return new ProtocolNode
        {
            Name = "Transmission Control Protocol",
            Summary = $"Src Port: {tcp.SourcePort}, " +
            $"Dst Port: {tcp.DestinationPort}",
            Fields = [
                new ProtocolField("Source Port", tcp.SourcePort.ToString()),
                new ProtocolField("Destination Port", tcp.DestinationPort.ToString()),
                new ProtocolField("Sequence", tcp.SequenceNumber.ToString()),
                new ProtocolField("Flags", $"SYN={tcp.Synchronize} ACK={tcp.Acknowledgment}"),
                ],
            Children = []
        };
    }
}
