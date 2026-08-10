using PacketDotNet;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing.Decoders;

/// <summary>ARP 패킷을 파싱하는 디코더</summary>
public sealed class ArpDecoder : IProtocolDecoder
{
    private const int MinimumFrameLength = PacketParser.EthernetHeader + PacketParser.ArpPayload;

    public string ProtocolName => "ARP";

    public bool CanDecode(byte[] data, int offset, string? hint)
        => hint == "ARP";

    public ProtocolNode Decode(byte[] data, int offset, string? hint)
        => PacketParser.Decode<ArpPacket>(data, ProtocolName, MinimumFrameLength, arp => new ProtocolNode
        {
            Name = "Address Resolution Protocol",
            // Wireshark 스타일 요약: 요청은 질문 형태로, 응답은 답 형태로 읽힌다
            Summary = arp.Operation == ArpOperation.Request
                ? $"Who has {arp.TargetProtocolAddress}? Tell {arp.SenderProtocolAddress}"
                : $"{arp.SenderProtocolAddress} is at {arp.SenderHardwareAddress}",
            Fields =
            [
                new ProtocolField("Operation", arp.Operation.ToString()),
                new ProtocolField("Sender MAC", arp.SenderHardwareAddress.ToString()),
                new ProtocolField("Sender IP", arp.SenderProtocolAddress.ToString()),
                new ProtocolField("Target MAC", arp.TargetHardwareAddress.ToString()),
                new ProtocolField("Target IP", arp.TargetProtocolAddress.ToString()),
            ],
            Children = []
        });
}
