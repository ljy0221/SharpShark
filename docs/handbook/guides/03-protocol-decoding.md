# 03. 프로토콜 디코딩

> 원시 바이트가 어떻게 프로토콜 트리로 바뀌는지, 새 프로토콜을 어떻게 추가하는지.
> **관련 코드:** `src/SharpShark.Infra.Parsing/**`, `src/SharpShark.App/Parsing/ProtocolTreeBuilder.cs`, `src/SharpShark.Domain/Abstractions/` **관련 WBS:** 1.1.4

## 무엇을 푸는 문제인가

캡처된 패킷은 `byte[]` 하나다. 이걸 Wireshark처럼 계층별로 펼쳐 보여주려면 "이 바이트 뭉치는 Ethernet 프레임이고, 그 안에 IPv4가 있고, 그 안에 TCP가 있다"를 알아내야 한다.

문제는 **다음 계층이 무엇인지 이전 계층만 안다**는 점이다. Ethernet의 EtherType 필드가 `0x0800`이면 IPv4, IPv4의 Protocol 필드가 `6`이면 TCP다. 계층마다 규칙이 다르고, 프로토콜은 앞으로 계속 추가된다.

## 전체 흐름

`ProtocolTreeBuilder`가 **hint를 바통처럼 넘기며** 디코더를 이어 달린다.

```
byte[]  ──►  hint = null
                │
                ▼
        DecoderRegistry.FindDecoder(hint: null)  ──►  EthernetDecoder
                │                                          │
                │                                     NextHint = "IPv4"
                ▼                                          │
        FindDecoder(hint: "IPv4")  ─────────────────►  IPv4Decoder
                │                                          │
                │                                     NextHint = "TCP"
                ▼                                          │
        FindDecoder(hint: "TCP")  ──────────────────►  TcpDecoder
                                                           │
                                                     NextHint = null  ──► 종료
```

결과는 `IReadOnlyList<ProtocolNode>` — 계층 순서대로 늘어선 평평한 목록이다.

체인이 끝나는 조건은 셋이다.

1. 디코더가 `NextHint = null`을 준다 (최종 계층)
2. `NextHint`는 있는데 처리할 디코더가 등록돼 있지 않다 (예: `"IPv6"`)
3. 파싱에 실패해 malformed 노드가 나온다 (malformed 노드에는 `NextHint`가 없다)

## 핵심 타입

| 타입 | 위치 | 역할 |
|------|------|------|
| `IProtocolDecoder` | `Domain/Abstractions/` | 한 계층을 해석하는 계약. `CanDecode` / `Decode` / `ProtocolName` |
| `DecoderRegistry` | `Domain/Abstractions/` | 등록된 디코더 중 `CanDecode`가 참인 **첫 번째**를 고른다 |
| `ProtocolTreeBuilder` | `App/Parsing/` | hint를 따라 체인을 돌린다 |
| `ProtocolNode` | `Domain/Protocols/` | 한 계층의 결과. `Fields`, `Summary`, `NextHint`, `IsMalformed` |
| `PacketParser` | `Infra.Parsing/` | PacketDotNet 호출과 malformed 처리를 감싼 internal 헬퍼 |

`IProtocolDecoder`와 `DecoderRegistry`가 `Domain`에 있는 이유는 [01. 솔루션 구조와 계층](01-solution-layout.md)을 참고한다. 규칙 자체에는 PacketDotNet이 필요 없다.

## 쿡북 — 새 프로토콜 디코더 추가하기

IPv6를 예로 든다.

**1. 상위 계층이 hint를 주는지 확인한다.**
`EthernetDecoder`의 `NextHint` switch에 `EthernetType.IPv6 => "IPv6"`이 이미 있다. 없다면 먼저 추가한다.

**2. `Infra.Parsing/Decoders/IPv6Decoder.cs`를 만든다.**
기존 디코더를 그대로 베낀 뒤 세 군데만 바꾸면 된다.

```csharp
public sealed class IPv6Decoder : IProtocolDecoder
{
    // (1) 이 계층이 온전하려면 프레임이 최소 몇 바이트여야 하는가 — 누적값이다
    private const int MinimumFrameLength = PacketParser.EthernetHeader + 40;

    public string ProtocolName => "IPv6";

    // (2) 어떤 hint에 반응하는가
    public bool CanDecode(byte[] data, int offset, string? hint) => hint == "IPv6";

    // (3) 무엇을 꺼내 보여줄 것인가
    public ProtocolNode Decode(byte[] data, int offset, string? hint)
        => PacketParser.Decode<IPv6Packet>(data, ProtocolName, MinimumFrameLength, ip => new ProtocolNode
        {
            Name = "Internet Protocol v6",
            Summary = $"Src: {ip.SourceAddress}, Dst: {ip.DestinationAddress}",
            Fields = [ /* ... */ ],
            NextHint = ip.NextHeader switch { /* ... */ }
        });
}
```

**3. `DecoderRegistry`에 등록한다.**
현재는 DI 조립 코드가 없어 등록 지점이 테스트뿐이다. WBS 1.1.6.1에서 `App.xaml.cs`에 DI 컨테이너가 생기면 거기에 모인다.

**4. 테스트를 쓴다.**
`tests/SharpShark.Infra.Parsing.Tests/TestPackets.cs`에 프레임 바이트를 손으로 조립하고, `DecoderTests.cs`에 필드 검증 + malformed 케이스를 추가한다. 조립 방법은 [02. 빌드·테스트 환경](02-build-and-test.md) 참고.

**중요:** `MalformedPacketTests.Decoders` 목록에도 새 디코더를 추가한다. 그래야 잘린 프레임 방어가 자동으로 검증된다.

## Malformed 패킷 처리

네트워크에서 들어오는 바이트는 신뢰할 수 없다. 잘린 프레임, 조작된 길이 필드가 섞여 들어온다. **패킷 하나가 잘못됐다고 캡처가 멈추면 안 된다** (FR-032, NFR-021).

`PacketParser.Decode`가 세 겹으로 막는다.

1. **길이 검사** — `data.Length < MinimumFrameLength`면 파싱 자체를 안 한다
2. **null 검사** — `Extract<T>()`가 해당 계층을 못 찾으면 null
3. **예외 차단** — 파싱과 **필드 접근까지** `try`로 감싼다

실패하면 `IsMalformed = true`인 노드를 돌려주고, 그 노드에는 `NextHint`가 없어 체인이 거기서 깔끔히 끊긴다.

## 함정

**PacketDotNet은 3바이트짜리 프레임에도 `EthernetPacket`을 만들어준다.** 예외도 안 던지고 null도 아니다. 필드를 읽으면 쓰레기 값이 나온다.

처음에는 `Extract<T>()`의 null 검사만 두고 "malformed 처리 끝"이라고 생각했는데, 잘린 프레임 테스트를 쓰자마자 `IsMalformed = false`인 정상 노드가 나와서 실패했다. **길이 검사가 별도로 필요한 이유가 이것이다.**

교훈: 파서 라이브러리가 "실패를 어떻게 알리는지"를 확인하지 않고 가정하면 안 된다. 예외를 던질 수도, null을 줄 수도, 아무 일 없다는 듯 쓰레기를 줄 수도 있다.

**길이 상수는 누적값이다.** 각 디코더가 프레임 **처음부터** 다시 파싱하기 때문에, TCP 디코더의 최소 길이는 20이 아니라 `14(Ethernet) + 20(IPv4) + 20(TCP) = 54`다. 아래 "아직 안 된 것"의 재파싱 문제와 이어진다.

**`DecoderRegistry`는 먼저 등록된 디코더를 고른다.** `CanDecode`가 겹치는 디코더를 두 개 등록하면 나중 것은 영원히 호출되지 않는다.

## 아직 안 된 것

- **모든 디코더가 프레임을 처음부터 다시 파싱한다.** `PacketParser.Decode`는 매번 `Packet.ParsePacket(LinkLayers.Ethernet, data)`를 호출한다. 4계층 패킷이면 같은 프레임을 4번 파싱하는 셈이다. `IProtocolDecoder`에 `offset` 파라미터가 있지만 **어느 디코더도 쓰지 않는다.** 1,000 pps(NFR-001)를 만족하려면 상위 계층이 파싱한 `Packet` 객체를 하위로 넘기도록 인터페이스를 바꿔야 한다. 인터페이스 변경이므로 착수 시 ADR을 남긴다.
- **`ProtocolNode.Children`과 `RawDataRange`가 비어 있다.** 트리가 실제로는 평평한 목록이고, Hex 뷰 연동(Phase 2)에 필요한 바이트 범위도 채워지지 않는다.
- **체인 무한 루프를 막는 장치가 없다.** 디코더가 자기가 받은 hint를 그대로 `NextHint`로 돌려주면 `ProtocolTreeBuilder`의 `while(true)`가 영원히 돈다. 현재 디코더들은 그러지 않지만 계약으로 강제되지 않는다.
- **IPv6 디코더가 없다.** `EthernetDecoder`는 이미 `"IPv6"` hint를 주지만 받는 쪽이 없어 체인이 Ethernet에서 끊긴다 (설계상 Phase 3).
- **TCP/UDP 페이로드 해석이 없다.** HTTP 등 응용 계층은 Phase 5.
