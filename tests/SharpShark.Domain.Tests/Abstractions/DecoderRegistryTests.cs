using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Protocols;

namespace SharpShark.Domain.Tests.Abstractions;

public class DecoderRegistryTests
{
    /// <summary>지정한 hint에만 반응하는 최소 디코더</summary>
    private sealed class StubDecoder(string name, string? acceptedHint) : IProtocolDecoder
    {
        public string ProtocolName => name;

        public bool CanDecode(byte[] data, int offset, string? hint) => hint == acceptedHint;

        public ProtocolNode Decode(byte[] data, int offset, string? hint)
            => new() { Name = name };
    }

    private static readonly byte[] AnyData = [0x01, 0x02];

    [Fact]
    public void hint에_맞는_디코더를_반환한다()
    {
        var registry = new DecoderRegistry([
            new StubDecoder("Ethernet", null),
            new StubDecoder("IPv4", "IPv4"),
        ]);

        var decoder = registry.FindDecoder(AnyData, 0, "IPv4");

        Assert.Equal("IPv4", decoder?.ProtocolName);
    }

    [Fact]
    public void hint가_null이면_최상위_디코더를_반환한다()
    {
        var registry = new DecoderRegistry([
            new StubDecoder("Ethernet", null),
            new StubDecoder("IPv4", "IPv4"),
        ]);

        var decoder = registry.FindDecoder(AnyData, 0, null);

        Assert.Equal("Ethernet", decoder?.ProtocolName);
    }

    [Fact]
    public void 맞는_디코더가_없으면_null을_반환한다()
    {
        var registry = new DecoderRegistry([new StubDecoder("IPv4", "IPv4")]);

        Assert.Null(registry.FindDecoder(AnyData, 0, "IPv6"));
    }

    [Fact]
    public void 후보가_여럿이면_먼저_등록된_디코더가_이긴다()
    {
        var registry = new DecoderRegistry([
            new StubDecoder("먼저", "TCP"),
            new StubDecoder("나중", "TCP"),
        ]);

        Assert.Equal("먼저", registry.FindDecoder(AnyData, 0, "TCP")?.ProtocolName);
    }

    [Fact]
    public void 디코더가_하나도_없으면_null을_반환한다()
    {
        var registry = new DecoderRegistry([]);

        Assert.Null(registry.FindDecoder(AnyData, 0, null));
    }
}
