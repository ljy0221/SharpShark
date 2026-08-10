namespace SharpShark.Infra.Parsing.Tests;

/// <summary>
/// 테스트용 원시 패킷 바이트를 손으로 조립한다.
///
/// 실제 캡처 파일을 쓰지 않는 이유: Npcap도 pcap 리더도 없는 CI에서 돌아야 하고,
/// 헤더 필드가 어떤 바이트에서 오는지 눈으로 확인되는 편이 학습에 낫다.
/// </summary>
internal static class TestPackets
{
    // --- Ethernet (14 bytes) ---
    private static readonly byte[] DstMac = [0x00, 0x11, 0x22, 0x33, 0x44, 0x55];
    private static readonly byte[] SrcMac = [0x66, 0x77, 0x88, 0x99, 0xAA, 0xBB];

    public const string DstMacText = "001122334455";
    public const string SrcMacText = "66778899AABB";

    private static byte[] Ethernet(ushort etherType) =>
    [
        .. DstMac,
        .. SrcMac,
        (byte)(etherType >> 8), (byte)(etherType & 0xFF),
    ];

    // --- IPv4 (20 bytes, 옵션 없음) ---
    public const string SrcIpText = "192.168.0.1";
    public const string DstIpText = "192.168.0.2";
    public const byte Ttl = 64;

    private static byte[] IPv4(byte protocol, ushort payloadLength) =>
    [
        0x45,                                   // Version 4, IHL 5 (=20바이트)
        0x00,                                   // DSCP / ECN
        (byte)((20 + payloadLength) >> 8),      // Total Length 상위
        (byte)((20 + payloadLength) & 0xFF),    // Total Length 하위
        0x12, 0x34,                             // Identification
        0x40, 0x00,                             // Flags(DF) / Fragment Offset
        Ttl,                                    // TTL
        protocol,                               // Protocol
        0x00, 0x00,                             // Header Checksum (파싱 시 검증 안 함)
        192, 168, 0, 1,                         // Source
        192, 168, 0, 2,                         // Destination
    ];

    // --- L4 헤더들 ---
    public const ushort TcpSrcPort = 1234;
    public const ushort TcpDstPort = 80;
    public const uint TcpSequence = 1;

    private static readonly byte[] TcpHeader =
    [
        0x04, 0xD2,             // Source Port 1234
        0x00, 0x50,             // Destination Port 80
        0x00, 0x00, 0x00, 0x01, // Sequence 1
        0x00, 0x00, 0x00, 0x00, // Acknowledgment
        0x50,                   // Data Offset 5 (=20바이트), Reserved
        0x02,                   // Flags: SYN
        0x20, 0x00,             // Window
        0x00, 0x00,             // Checksum
        0x00, 0x00,             // Urgent Pointer
    ];

    public const ushort UdpSrcPort = 53;
    public const ushort UdpDstPort = 1234;
    public const ushort UdpLength = 8;

    private static readonly byte[] UdpHeader =
    [
        0x00, 0x35,  // Source Port 53
        0x04, 0xD2,  // Destination Port 1234
        0x00, 0x08,  // Length 8 (헤더만, 페이로드 없음)
        0x00, 0x00,  // Checksum
    ];

    public const ushort IcmpId = 1;
    public const ushort IcmpSequence = 2;

    private static readonly byte[] IcmpEchoRequest =
    [
        0x08,        // Type 8 (Echo Request)
        0x00,        // Code 0
        0x00, 0x00,  // Checksum
        0x00, 0x01,  // Identifier 1
        0x00, 0x02,  // Sequence 2
    ];

    // --- 완성된 프레임 ---

    /// <summary>Ethernet + IPv4 + TCP(SYN)</summary>
    public static byte[] TcpSyn() =>
    [
        .. Ethernet(0x0800),
        .. IPv4(protocol: 6, payloadLength: 20),
        .. TcpHeader,
    ];

    /// <summary>Ethernet + IPv4 + UDP</summary>
    public static byte[] Udp() =>
    [
        .. Ethernet(0x0800),
        .. IPv4(protocol: 17, payloadLength: 8),
        .. UdpHeader,
    ];

    /// <summary>Ethernet + IPv4 + ICMP Echo Request</summary>
    public static byte[] IcmpEcho() =>
    [
        .. Ethernet(0x0800),
        .. IPv4(protocol: 1, payloadLength: 8),
        .. IcmpEchoRequest,
    ];

    /// <summary>Ethernet + ARP Request (who-has 192.168.0.2, tell 192.168.0.1)</summary>
    public static byte[] ArpRequest() =>
    [
        .. Ethernet(0x0806),
        0x00, 0x01,             // Hardware Type: Ethernet
        0x08, 0x00,             // Protocol Type: IPv4
        0x06,                   // Hardware Address Length
        0x04,                   // Protocol Address Length
        0x00, 0x01,             // Operation: Request
        .. SrcMac,              // Sender MAC
        192, 168, 0, 1,         // Sender IP
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // Target MAC (미지)
        192, 168, 0, 2,         // Target IP
    ];

    /// <summary>Ethernet 헤더 도중에 끊긴 프레임</summary>
    public static byte[] Truncated() => [0x00, 0x11, 0x22];

    /// <summary>EtherType은 IPv4인데 그 뒤가 없는 프레임</summary>
    public static byte[] EmptyIPv4Payload() => Ethernet(0x0800);
}
