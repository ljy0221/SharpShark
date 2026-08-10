using SharpShark.Domain.Protocols;
using SharpShark.Infra.Parsing.Decoders;

namespace SharpShark.Infra.Parsing.Tests.Decoders;

public class EthernetDecoderTests
{
    private readonly EthernetDecoder _decoder = new();

    [Fact]
    public void hint가_없을_때만_반응한다()
    {
        Assert.True(_decoder.CanDecode(TestPackets.TcpSyn(), 0, null));
        Assert.False(_decoder.CanDecode(TestPackets.TcpSyn(), 0, "IPv4"));
    }

    [Fact]
    public void 출발지와_목적지_MAC을_읽는다()
    {
        var node = _decoder.Decode(TestPackets.TcpSyn(), 0, null);

        Assert.False(node.IsMalformed);
        Assert.Equal(TestPackets.SrcMacText, node.Field("Source"));
        Assert.Equal(TestPackets.DstMacText, node.Field("Destination"));
    }

    [Theory]
    [InlineData(0x0800, "IPv4")]
    [InlineData(0x0806, "ARP")]
    public void EtherType에_따라_다음_계층_hint를_넘긴다(int etherType, string expectedHint)
    {
        var frame = etherType == 0x0800 ? TestPackets.TcpSyn() : TestPackets.ArpRequest();

        var node = _decoder.Decode(frame, 0, null);

        Assert.Equal(expectedHint, node.NextHint);
    }
}

public class IPv4DecoderTests
{
    private readonly IPv4Decoder _decoder = new();

    [Fact]
    public void IPv4_hint에만_반응한다()
    {
        Assert.True(_decoder.CanDecode(TestPackets.TcpSyn(), 0, "IPv4"));
        Assert.False(_decoder.CanDecode(TestPackets.TcpSyn(), 0, "IPv6"));
    }

    [Fact]
    public void 주소와_TTL을_읽는다()
    {
        var node = _decoder.Decode(TestPackets.TcpSyn(), 0, "IPv4");

        Assert.False(node.IsMalformed);
        Assert.Equal(TestPackets.SrcIpText, node.Field("Source"));
        Assert.Equal(TestPackets.DstIpText, node.Field("Destination"));
        Assert.Equal(TestPackets.Ttl.ToString(), node.Field("TTL"));
    }

    [Fact]
    public void Protocol_필드에_따라_다음_계층_hint를_넘긴다()
    {
        Assert.Equal("TCP", _decoder.Decode(TestPackets.TcpSyn(), 0, "IPv4").NextHint);
        Assert.Equal("UDP", _decoder.Decode(TestPackets.Udp(), 0, "IPv4").NextHint);
        Assert.Equal("ICMP", _decoder.Decode(TestPackets.IcmpEcho(), 0, "IPv4").NextHint);
    }
}

public class TcpDecoderTests
{
    private readonly TcpDecoder _decoder = new();

    [Fact]
    public void 포트와_시퀀스를_읽는다()
    {
        var node = _decoder.Decode(TestPackets.TcpSyn(), 0, "TCP");

        Assert.False(node.IsMalformed);
        Assert.Equal(TestPackets.TcpSrcPort.ToString(), node.Field("Source Port"));
        Assert.Equal(TestPackets.TcpDstPort.ToString(), node.Field("Destination Port"));
        Assert.Equal(TestPackets.TcpSequence.ToString(), node.Field("Sequence"));
    }

    [Fact]
    public void SYN_플래그를_표시한다()
    {
        var node = _decoder.Decode(TestPackets.TcpSyn(), 0, "TCP");

        Assert.Equal("SYN=True ACK=False", node.Field("Flags"));
    }

    [Fact]
    public void TCP는_최종_계층이므로_다음_hint가_없다()
    {
        Assert.Null(_decoder.Decode(TestPackets.TcpSyn(), 0, "TCP").NextHint);
    }
}

public class UdpDecoderTests
{
    private readonly UdpDecoder _decoder = new();

    [Fact]
    public void 포트와_길이를_읽는다()
    {
        var node = _decoder.Decode(TestPackets.Udp(), 0, "UDP");

        Assert.False(node.IsMalformed);
        Assert.Equal(TestPackets.UdpSrcPort.ToString(), node.Field("Source Port"));
        Assert.Equal(TestPackets.UdpDstPort.ToString(), node.Field("Destination Port"));
        Assert.Equal(TestPackets.UdpLength.ToString(), node.Field("Length"));
    }
}

public class IcmpDecoderTests
{
    private readonly IcmpDecoder _decoder = new();

    [Fact]
    public void ICMP_hint에만_반응한다()
    {
        Assert.True(_decoder.CanDecode(TestPackets.IcmpEcho(), 0, "ICMP"));
        Assert.False(_decoder.CanDecode(TestPackets.IcmpEcho(), 0, "TCP"));
    }

    [Fact]
    public void Echo_Request의_식별자와_시퀀스를_읽는다()
    {
        var node = _decoder.Decode(TestPackets.IcmpEcho(), 0, "ICMP");

        Assert.False(node.IsMalformed);
        Assert.Equal(TestPackets.IcmpId.ToString(), node.Field("Identifier"));
        Assert.Equal(TestPackets.IcmpSequence.ToString(), node.Field("Sequence"));
        Assert.Contains("Echo", node.Field("Type/Code"), StringComparison.OrdinalIgnoreCase);
    }
}

public class ArpDecoderTests
{
    private readonly ArpDecoder _decoder = new();

    [Fact]
    public void 송신자와_대상_주소를_읽는다()
    {
        var node = _decoder.Decode(TestPackets.ArpRequest(), 0, "ARP");

        Assert.False(node.IsMalformed);
        Assert.Equal(TestPackets.SrcMacText, node.Field("Sender MAC"));
        Assert.Equal(TestPackets.SrcIpText, node.Field("Sender IP"));
        Assert.Equal(TestPackets.DstIpText, node.Field("Target IP"));
    }

    [Fact]
    public void 요청은_who_has_형태로_요약한다()
    {
        var node = _decoder.Decode(TestPackets.ArpRequest(), 0, "ARP");

        Assert.Equal($"Who has {TestPackets.DstIpText}? Tell {TestPackets.SrcIpText}", node.Summary);
    }
}

/// <summary>
/// FR-032 / NFR-021 — 잘못된 패킷 하나가 캡처 전체를 죽이면 안 된다.
/// </summary>
public class MalformedPacketTests
{
    public static TheoryData<string, Func<byte[], ProtocolNode>> Decoders => new()
    {
        { "Ethernet", data => new EthernetDecoder().Decode(data, 0, null) },
        { "IPv4",     data => new IPv4Decoder().Decode(data, 0, "IPv4") },
        { "TCP",      data => new TcpDecoder().Decode(data, 0, "TCP") },
        { "UDP",      data => new UdpDecoder().Decode(data, 0, "UDP") },
        { "ICMP",     data => new IcmpDecoder().Decode(data, 0, "ICMP") },
        { "ARP",      data => new ArpDecoder().Decode(data, 0, "ARP") },
    };

    [Theory]
    [MemberData(nameof(Decoders))]
    public void 잘린_프레임에도_예외를_던지지_않고_malformed로_표시한다(
        string protocolName, Func<byte[], ProtocolNode> decode)
    {
        var node = decode(TestPackets.Truncated());

        Assert.True(node.IsMalformed);
        Assert.Equal(protocolName, node.Name);
    }

    [Theory]
    [MemberData(nameof(Decoders))]
    public void 빈_바이트_배열에도_예외를_던지지_않는다(
        string protocolName, Func<byte[], ProtocolNode> decode)
    {
        var node = decode([]);

        Assert.True(node.IsMalformed);
        Assert.Equal(protocolName, node.Name);
    }

    [Fact]
    public void 상위_계층만_있고_페이로드가_없으면_해당_계층은_malformed다()
    {
        var node = new IPv4Decoder().Decode(TestPackets.EmptyIPv4Payload(), 0, "IPv4");

        Assert.True(node.IsMalformed);
    }

    [Fact]
    public void malformed_노드는_다음_hint를_주지_않아_체인이_끊긴다()
    {
        var node = new EthernetDecoder().Decode(TestPackets.Truncated(), 0, null);

        Assert.Null(node.NextHint);
    }
}

internal static class ProtocolNodeAssertions
{
    /// <summary>필드 이름으로 값을 찾는다. 없으면 테스트를 실패시킨다.</summary>
    public static string Field(this ProtocolNode node, string fieldName)
    {
        var field = node.Fields.FirstOrDefault(f => f.Name == fieldName);
        Assert.True(field is not null,
            $"'{fieldName}' 필드가 없다. 존재하는 필드: {string.Join(", ", node.Fields.Select(f => f.Name))}");
        return field!.Value;
    }
}
