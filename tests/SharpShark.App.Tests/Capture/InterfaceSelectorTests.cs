using SharpShark.App.Capture;

namespace SharpShark.App.Tests.Capture;

public class InterfaceSelectorTests
{
    /// <summary>실제 Windows 환경에서 관찰된 목록 (2026-08-10 검증 시 캡처)</summary>
    private static readonly string[] RealWorldList =
    [
        "WAN Miniport (Network Monitor)",
        "WAN Miniport (IPv6)",
        "WAN Miniport (IP)",
        "Realtek PCIe GbE Family Controller",
        "Adapter for loopback traffic capture",
    ];

    [Fact]
    public void 의사_어댑터를_건너뛰고_물리_어댑터를_고른다()
    {
        Assert.Equal("Realtek PCIe GbE Family Controller", InterfaceSelector.PickDefault(RealWorldList));
    }

    [Fact]
    public void 첫_항목이_물리_어댑터면_그것을_고른다()
    {
        Assert.Equal("Intel Wi-Fi 6 AX201",
            InterfaceSelector.PickDefault(["Intel Wi-Fi 6 AX201", "WAN Miniport (IP)"]));
    }

    [Fact]
    public void 전부_의사_어댑터면_첫_항목이라도_고른다()
    {
        // 아무것도 안 고르는 것보다 낫다 — 사용자가 직접 바꿀 수 있다
        Assert.Equal("WAN Miniport (IP)",
            InterfaceSelector.PickDefault(["WAN Miniport (IP)", "Adapter for loopback traffic capture"]));
    }

    [Fact]
    public void 빈_목록이면_null을_반환한다()
    {
        Assert.Null(InterfaceSelector.PickDefault([]));
    }

    [Theory]
    [InlineData("WAN Miniport (IP)", false)]
    [InlineData("Adapter for loopback traffic capture", false)]
    [InlineData("Npcap Loopback Adapter", false)]
    [InlineData("Realtek PCIe GbE Family Controller", true)]
    [InlineData("Intel(R) Wi-Fi 6 AX201 160MHz", true)]
    public void 의사_어댑터_판정(string description, bool expected)
    {
        Assert.Equal(expected, InterfaceSelector.IsLikelyPhysical(description));
    }
}
