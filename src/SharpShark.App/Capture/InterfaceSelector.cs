namespace SharpShark.App.Capture;

/// <summary>
/// 캡처할 기본 인터페이스를 고른다.
/// </summary>
/// <remarks>
/// 목록의 첫 항목을 그냥 쓰면 안 된다. Windows에서 <c>CaptureDeviceList</c>의 앞자리는
/// 보통 <c>WAN Miniport</c> 같은 의사(pseudo) 어댑터라, 캡처를 시작해도 패킷이
/// 한 건도 안 들어오고 사용자는 이유를 알 수 없다.
///
/// 이름 문자열 매칭은 임시방편이다. <c>INetworkInterfaceProvider</c>가 설계(IF-07)대로
/// <c>NetworkInterfaceInfo(IsUp/IsLoopback)</c>를 주면 그 값으로 판단해야 한다.
///
/// UI와 스모크 하네스가 같은 규칙을 써야 하므로 App 계층에 둔다.
/// </remarks>
public static class InterfaceSelector
{
    private static readonly string[] PseudoAdapterMarkers =
    [
        "WAN Miniport",
        "loopback",
    ];

    /// <summary>의사 어댑터를 뺀 첫 항목. 전부 의사 어댑터면 그냥 첫 항목.</summary>
    /// <returns>목록이 비어 있으면 null</returns>
    public static string? PickDefault(IReadOnlyList<string> interfaces)
        => interfaces.FirstOrDefault(IsLikelyPhysical) ?? interfaces.FirstOrDefault();

    public static bool IsLikelyPhysical(string description)
        => !PseudoAdapterMarkers.Any(
            marker => description.Contains(marker, StringComparison.OrdinalIgnoreCase));
}
