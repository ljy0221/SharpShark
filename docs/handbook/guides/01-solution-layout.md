# 01. 솔루션 구조와 계층

> SharpShark의 코드가 어느 프로젝트에 왜 나뉘어 있는지, 참조가 어느 방향으로 흐르는지.
> **관련 코드:** `SharpShark.slnx`, `src/**` **관련 WBS:** 1.1.2

## 무엇을 푸는 문제인가

패킷 분석기는 세 가지가 뒤섞이기 쉽다.

- **UI** — WPF 창, 데이터그리드, 트리뷰
- **외부 라이브러리** — SharpPcap(캡처), PacketDotNet(파싱). 둘 다 네이티브 드라이버(Npcap)에 의존한다
- **우리 도메인** — "패킷", "프로토콜 트리", "캡처 세션"

한 프로젝트에 다 넣으면 패킷 파싱 로직을 테스트하려고 WPF와 Npcap을 띄워야 한다. 그래서 4계층으로 나눴다.

## 전체 흐름

```
SharpShark.UI            (WPF, net10.0-windows)
   │  참조
   ├──────────────► SharpShark.App        (유스케이스 조율)
   │                     │
   ├──────────────► SharpShark.Infra.Capture   (SharpPcap 래핑)
   │                     │
   └──────────────► SharpShark.Infra.Parsing   (PacketDotNet 래핑)
                         │
                         ▼
                   SharpShark.Domain      (모델 + 추상화, 의존성 없음)
```

핵심은 **화살표가 전부 `Domain`을 향한다**는 것이다. `Domain`은 어떤 프로젝트도 참조하지 않고, NuGet 패키지도 하나 없다. 순수 C#이다.

## 핵심 타입

| 프로젝트 | 위치 | 무엇이 사는가 |
|---------|------|-------------|
| `SharpShark.Domain` | `Capture/` | `CapturedPacket`, `CaptureSession`, `CaptureState` |
| | `Protocols/` | `ProtocolNode`, `ProtocolField` — 프로토콜 트리의 모양 |
| | `Abstractions/` | `ICaptureService`, `IProtocolDecoder`, `INetworkInterfaceProvider`, `DecoderRegistry` |
| `SharpShark.Infra.Capture` | | `SharpPcapCaptureService`, `SharpPcapInterfaceProvider` — `ICaptureService` 등의 구현 |
| `SharpShark.Infra.Parsing` | `Decoders/` | `EthernetDecoder`, `IPv4Decoder`, `TcpDecoder`, `UdpDecoder` — `IProtocolDecoder`의 구현 |
| `SharpShark.App` | `Parsing/` | `ProtocolTreeBuilder` — 디코더들을 엮어 트리를 만드는 흐름 |
| `SharpShark.UI` | | WPF. 현재는 빈 `MainWindow` |

## 왜 이렇게 했나

**의존성 역전이 실제로 걸리는 지점.** `SharpPcapCaptureService`는 `Infra.Capture`에 있지만, 그게 구현하는 `ICaptureService`는 `Domain`에 있다. 그래서 `Domain`과 `App`은 SharpPcap이 있는지도 모른다. 캡처 라이브러리를 갈아끼우면 `Infra.Capture`만 다시 쓰면 된다.

`DecoderRegistry`가 `Domain/Abstractions/`에 있는 것도 같은 이유다 — "디코더 목록에서 맞는 걸 고른다"는 규칙 자체에는 PacketDotNet이 필요 없다. 구현체만 `Infra.Parsing`에 있다.

> 참고: `docs/phase1/06_architecture.md`는 `DecoderRegistry`를 `Infra.Parsing`에, `07_interfaces.md`는 App 계층에 두는 것으로 적고 있다. 설계 문서 두 곳이 서로 어긋났고, 실제 코드는 `Domain/Abstractions/`에 뒀다. **코드가 맞다** — 위 이유 때문이다.

**타깃 프레임워크.** `Domain`/`App`/`Infra.*`는 `net10.0`(플랫폼 무관), `UI`만 `net10.0-windows`다. 이렇게 두면 아래 세 계층은 Windows가 아니어도 컴파일·테스트된다.

**DI 컨테이너는 UI만.** `Microsoft.Extensions.DependencyInjection`은 `SharpShark.UI.csproj`에만 들어 있다. 조립은 앱 진입점에서만 하고, 아래 계층은 생성자로 의존성을 받기만 한다 (`ProtocolTreeBuilder(DecoderRegistry)`).

## 함정

**`Application`이라는 이름은 WPF에서 쓸 수 없다.** 이 계층은 원래 `SharpShark.Application`이었고 UI가 참조하는 순간 빌드가 깨졌다. → [ADR-0001](../adr/0001-app-layer-namespace.md)

**빌드 명령은 `.slnx`를 가리켜야 한다.** 이 솔루션은 구형 `.sln`이 아니라 XML 기반 `SharpShark.slnx`다.

```bash
dotnet build SharpShark.slnx
```

## 아직 안 된 것

- **로깅 계층(`SharpShark.Infra.Logging`)이 없다.** 설계에는 있으나 미구현 (WBS 1.1.6.2).
- **UI가 빈 창이다.** MVVM 인프라·뷰·뷰모델 전부 미구현 (WBS 1.1.5).
- **DI 조립 코드가 없다.** 패키지만 참조돼 있고 `App.xaml.cs`에는 컨테이너 구성이 없다 (WBS 1.1.6.1).

빌드·테스트 환경은 [02. 빌드·테스트 환경](02-build-and-test.md)에서 다룬다.
