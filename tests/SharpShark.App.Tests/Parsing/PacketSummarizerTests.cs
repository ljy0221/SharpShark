using SharpShark.App.Parsing;
using SharpShark.Domain.Protocols;

namespace SharpShark.App.Tests.Parsing;

public class PacketSummarizerTests
{
    private static ProtocolNode Node(
        string name,
        string summary = "",
        bool isMalformed = false,
        params (string Name, string Value)[] fields)
        => new()
        {
            Name = name,
            Summary = summary,
            IsMalformed = isMalformed,
            Fields = [.. fields.Select(f => new ProtocolField(f.Name, f.Value))]
        };

    private static ProtocolNode Ethernet() => Node(
        "Ethernet", "Src: AA, Dst: BB",
        fields: [("Source", "AABBCCDDEEFF"), ("Destination", "112233445566")]);

    private static ProtocolNode IPv4() => Node(
        "Internet Protocol v4", "Src: 192.168.0.1, Dst: 8.8.8.8",
        fields: [("Source", "192.168.0.1"), ("Destination", "8.8.8.8")]);

    [Fact]
    public void 가장_깊은_계층이_프로토콜_이름이_된다()
    {
        var summary = PacketSummarizer.Summarize([
            Ethernet(), IPv4(), Node("Transmission Control Protocol", "Src Port: 443")]);

        Assert.Equal("TCP", summary.ProtocolName);
    }

    [Fact]
    public void 긴_프로토콜_이름을_목록용_짧은_이름으로_줄인다()
    {
        Assert.Equal("IPv4", PacketSummarizer.Summarize([Ethernet(), IPv4()]).ProtocolName);
        Assert.Equal("UDP", PacketSummarizer.Summarize([Node("User Datagram Protocol")]).ProtocolName);
        Assert.Equal("ICMP", PacketSummarizer.Summarize([Node("Internet Control Message Protocol")]).ProtocolName);
        Assert.Equal("ARP", PacketSummarizer.Summarize([Node("Address Resolution Protocol")]).ProtocolName);
    }

    [Fact]
    public void 주소는_주소를_가진_가장_깊은_계층에서_가져온다()
    {
        // TCP에는 Source/Destination 필드가 없으므로 IPv4까지 내려가야 한다
        var summary = PacketSummarizer.Summarize([
            Ethernet(), IPv4(), Node("Transmission Control Protocol", "Src Port: 443")]);

        Assert.Equal("192.168.0.1", summary.Source);
        Assert.Equal("8.8.8.8", summary.Destination);
    }

    [Fact]
    public void IP가_없으면_Ethernet의_MAC을_쓴다()
    {
        var summary = PacketSummarizer.Summarize([Ethernet()]);

        Assert.Equal("AABBCCDDEEFF", summary.Source);
        Assert.Equal("112233445566", summary.Destination);
    }

    [Fact]
    public void ARP는_Sender_Target_IP를_주소로_쓴다()
    {
        var arp = Node("Address Resolution Protocol", "Who has 192.168.0.2? Tell 192.168.0.1",
            fields: [("Sender IP", "192.168.0.1"), ("Target IP", "192.168.0.2")]);

        var summary = PacketSummarizer.Summarize([Ethernet(), arp]);

        Assert.Equal("192.168.0.1", summary.Source);
        Assert.Equal("192.168.0.2", summary.Destination);
    }

    [Fact]
    public void Info는_가장_깊은_계층의_요약이다()
    {
        var summary = PacketSummarizer.Summarize([
            Ethernet(), IPv4(), Node("Transmission Control Protocol", "Src Port: 443, Dst Port: 51000")]);

        Assert.Equal("Src Port: 443, Dst Port: 51000", summary.Info);
    }

    [Fact]
    public void malformed_계층은_Info에_표시하고_주소는_상위_계층에서_찾는다()
    {
        var broken = Node("TCP", isMalformed: true);

        var summary = PacketSummarizer.Summarize([Ethernet(), IPv4(), broken]);

        Assert.Equal("[Malformed Packet]", summary.Info);
        Assert.Equal("TCP", summary.ProtocolName);
        Assert.Equal("192.168.0.1", summary.Source);
    }

    [Fact]
    public void 빈_트리는_Unknown으로_요약한다()
    {
        var summary = PacketSummarizer.Summarize([]);

        Assert.Equal("Unknown", summary.ProtocolName);
        Assert.Equal("-", summary.Source);
        Assert.Equal("-", summary.Destination);
    }
}
