using SharpShark.App.Parsing;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Capture;
using SharpShark.Domain.Protocols;

namespace SharpShark.App.Tests.Parsing;

public class ProtocolTreeBuilderTests
{
    /// <summary>지정한 hint에 반응하고, 다음 hint를 그대로 넘겨주는 최소 디코더</summary>
    private sealed class StubDecoder(string name, string? acceptedHint, string? nextHint) : IProtocolDecoder
    {
        public string ProtocolName => name;

        public bool CanDecode(byte[] data, int offset, string? hint) => hint == acceptedHint;

        public ProtocolNode Decode(byte[] data, int offset, string? hint)
            => new() { Name = name, NextHint = nextHint };
    }

    private static CapturedPacket Packet() => new()
    {
        Number = 1,
        CapturedAt = DateTime.UtcNow,
        RawData = [0x01, 0x02, 0x03]
    };

    private static ProtocolTreeBuilder BuilderWith(params IProtocolDecoder[] decoders)
        => new(new DecoderRegistry(decoders));

    [Fact]
    public void hint를_따라_디코더_체인을_순서대로_실행한다()
    {
        var builder = BuilderWith(
            new StubDecoder("Ethernet", null, "IPv4"),
            new StubDecoder("IPv4", "IPv4", "TCP"),
            new StubDecoder("TCP", "TCP", null));

        var nodes = builder.Build(Packet());

        Assert.Equal(["Ethernet", "IPv4", "TCP"], nodes.Select(n => n.Name));
    }

    [Fact]
    public void NextHint가_null이면_체인이_끝난다()
    {
        var builder = BuilderWith(new StubDecoder("Ethernet", null, null));

        var nodes = builder.Build(Packet());

        Assert.Single(nodes);
    }

    [Fact]
    public void 처리할_디코더가_없는_hint를_만나면_거기서_멈춘다()
    {
        // IPv6 디코더를 아직 등록하지 않은 상황
        var builder = BuilderWith(new StubDecoder("Ethernet", null, "IPv6"));

        var nodes = builder.Build(Packet());

        Assert.Equal(["Ethernet"], nodes.Select(n => n.Name));
    }

    [Fact]
    public void 최상위_디코더가_없으면_빈_트리를_반환한다()
    {
        var builder = BuilderWith(new StubDecoder("IPv4", "IPv4", null));

        Assert.Empty(builder.Build(Packet()));
    }
}
