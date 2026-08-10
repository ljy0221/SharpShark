using SharpShark.Domain.Capture;
using SharpShark.Domain.Protocols;

namespace SharpShark.App.Parsing;

/// <summary>
/// 프로토콜 트리에서 패킷 목록 한 줄에 쓸 값을 뽑는다.
///
/// 규칙은 Wireshark를 따른다 — <b>가장 깊은 계층이 이긴다</b>.
/// TCP 패킷이면 Protocol 칸에 "Ethernet"이 아니라 "TCP"가 나와야 한다.
/// </summary>
public static class PacketSummarizer
{
    private const string Unknown = "-";

    public static PacketSummary Summarize(IReadOnlyList<ProtocolNode> nodes)
    {
        if (nodes.Count == 0)
            return new PacketSummary(Unknown, Unknown, "Unknown", "파싱할 수 없는 패킷");

        var deepest = nodes[^1];

        // 주소는 주소를 가진 가장 깊은 계층에서 가져온다.
        // IP가 있으면 IP를, ARP뿐이면 ARP의 IP를, Ethernet뿐이면 MAC을 쓴다.
        var (source, destination) = FindAddresses(nodes);

        return new PacketSummary(
            Source: source,
            Destination: destination,
            ProtocolName: ProtocolLabel(deepest),
            Info: deepest.IsMalformed ? "[Malformed Packet]" : deepest.Summary);
    }

    /// <summary>
    /// 트리 노드의 Name은 "Transmission Control Protocol"처럼 길다.
    /// 목록의 Protocol 칸(80px)에는 짧은 이름이 필요하다.
    /// </summary>
    private static string ProtocolLabel(ProtocolNode node) => node.Name switch
    {
        "Ethernet" => "Ethernet",
        "Internet Protocol v4" => "IPv4",
        "Transmission Control Protocol" => "TCP",
        "User Datagram Protocol" => "UDP",
        "Internet Control Message Protocol" => "ICMP",
        "Address Resolution Protocol" => "ARP",
        // malformed 노드는 ProtocolName이 그대로 들어와 이미 짧다
        var other => other
    };

    private static (string Source, string Destination) FindAddresses(IReadOnlyList<ProtocolNode> nodes)
    {
        // 뒤에서부터 훑어 주소를 가진 첫 계층을 쓴다
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            var node = nodes[i];
            if (node.IsMalformed) continue;

            // ARP는 Sender/Target, 나머지는 Source/Destination을 쓴다
            var source = Field(node, "Source") ?? Field(node, "Sender IP");
            var destination = Field(node, "Destination") ?? Field(node, "Target IP");

            if (source is not null && destination is not null)
                return (source, destination);
        }

        return (Unknown, Unknown);
    }

    private static string? Field(ProtocolNode node, string name)
        => node.Fields.FirstOrDefault(f => f.Name == name)?.Value;
}
