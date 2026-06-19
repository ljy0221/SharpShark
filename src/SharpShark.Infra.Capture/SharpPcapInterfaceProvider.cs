using SharpPcap;
using SharpShark.Domain.Abstractions;

namespace SharpShark.Infra.Capture;

/// <summary>SharpPcap을 통해 사용 가능한 네트워크 인터페이스 목록을 반환</summary>
public sealed class SharpPcapInterfaceProvider : INetworkInterfaceProvider
{
    public IReadOnlyList<string> GetAvailableInterfaces()
    {
        return CaptureDeviceList.Instance
            .Select(d => d.Description)
            .ToList();
    }
}