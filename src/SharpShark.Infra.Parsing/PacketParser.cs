using PacketDotNet;
using SharpShark.Domain.Protocols;

namespace SharpShark.Infra.Parsing;

/// <summary>
/// PacketDotNet 파싱을 감싸는 공용 헬퍼.
/// 디코더들이 malformed 패킷 처리를 각자 중복 구현하지 않도록 한 곳에 모았다.
/// </summary>
internal static class PacketParser
{
    // 각 계층 헤더의 최소 길이. 옵션이 붙으면 더 길어질 수 있으므로 어디까지나 하한이다.
    public const int EthernetHeader = 14;
    public const int IPv4MinHeader = 20;   // 옵션 없을 때
    public const int TcpMinHeader = 20;    // 옵션 없을 때
    public const int UdpHeader = 8;
    public const int IcmpMinHeader = 8;
    public const int ArpPayload = 28;

    /// <summary>
    /// Ethernet 프레임에서 원하는 계층을 꺼내 노드를 만든다.
    /// 프레임이 짧거나 파싱에 실패하면 malformed 노드를 돌려준다.
    /// </summary>
    /// <param name="data">캡처된 프레임 전체 (Ethernet 헤더부터)</param>
    /// <param name="protocolName">malformed 노드에 쓸 이름</param>
    /// <param name="minimumFrameLength">
    /// 이 계층이 온전하려면 프레임 전체가 최소 몇 바이트여야 하는가.
    /// 디코더가 매번 프레임 처음부터 다시 파싱하므로 누적값(예: TCP = 14+20+20)을 넘긴다.
    /// </param>
    /// <param name="build">파싱에 성공했을 때 노드를 만드는 함수</param>
    /// <remarks>
    /// 길이 검사가 왜 따로 필요한가: PacketDotNet은 3바이트짜리 프레임에도
    /// 예외 없이 EthernetPacket 객체를 만들어준다. 필드를 읽으면 쓰레기 값이 나오거나
    /// 뒤늦게 예외가 난다. 그래서 파싱 전에 길이로 먼저 걸러낸다.
    ///
    /// 그럼에도 try로 감싸는 이유: 여기서 다루는 바이트는 네트워크에서 그대로 들어온
    /// 신뢰할 수 없는 입력이다. 길이는 맞지만 내부 필드가 조작된 경우 PacketDotNet이
    /// 어떤 예외를 던질지 문서화돼 있지 않다. build() 안의 필드 접근까지 함께 감싸는 것도
    /// 이 때문이다. 패킷 하나가 잘못됐다고 캡처 전체가 죽으면 안 된다 (FR-032, NFR-021).
    /// </remarks>
    public static ProtocolNode Decode<T>(
        byte[] data,
        string protocolName,
        int minimumFrameLength,
        Func<T, ProtocolNode> build) where T : Packet
    {
        if (data.Length < minimumFrameLength)
            return Malformed(protocolName);

        try
        {
            var layer = Packet.ParsePacket(LinkLayers.Ethernet, data).Extract<T>();
            return layer is null ? Malformed(protocolName) : build(layer);
        }
        catch (Exception)
        {
            return Malformed(protocolName);
        }
    }

    /// <summary>파싱에 실패한 계층을 표현하는 노드. NextHint가 없으므로 트리는 여기서 끊긴다.</summary>
    public static ProtocolNode Malformed(string protocolName) => new()
    {
        Name = protocolName,
        Summary = "[Malformed Packet]",
        IsMalformed = true
    };
}
