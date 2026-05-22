# 시스템 아키텍처 (System Architecture)

**프로젝트명:** SharpShark — C#/WPF 기반 네트워크 패킷 분석기

**문서 버전:** v1.0
**작성일:** 2026-05-15
**작성자:** 대전싸피
**문서 상태:** Draft
**관련 문서:** 02_srs.md, 03_use_cases.md, 05_wireframes.md

---

## 1. 개요

### 1.1 목적

본 문서는 SharpShark의 소프트웨어 아키텍처를 정의한다. 다음 항목을 포함한다:

- 계층 구조 및 의존성 방향
- 모듈/프로젝트 분할
- 데이터 흐름 및 스레딩 모델
- 메모리 관리 전략
- 의존성 주입 구조
- 확장성 설계 (플러그인 디코더)

### 1.2 아키텍처 원칙

본 프로젝트는 다음 원칙을 따른다.

1. **계층적 의존성 (Layered Dependency)** — 상위 계층만 하위 계층에 의존. 역방향 의존 금지.
2. **의존성 역전 (Dependency Inversion)** — Application/Domain은 추상화에만 의존, 구현은 Infrastructure에서 제공.
3. **단일 책임 (Single Responsibility)** — 한 클래스는 하나의 책임만.
4. **확장에는 열려있고 수정에는 닫혀있게 (Open/Closed)** — 새 프로토콜 디코더는 기존 코드 수정 없이 추가 가능 (NFR-031).
5. **UI 스레드 보호** — 캡처 스레드와 UI 스레드를 명확히 분리. 큐 + Dispatcher 패턴으로만 통신 (NFR-001, NFR-002).

---

## 2. 계층 구조

### 2.1 4계층 아키텍처

본 프로젝트는 Clean Architecture를 단순화한 4계층 구조를 채택한다.

```
┌─────────────────────────────────────────────────────────┐
│  Presentation Layer (SharpShark.UI)                     │
│  - WPF Views, ViewModels, Converters, Behaviors         │
└───────────────────────────┬─────────────────────────────┘
                            │ 의존
                            ▼
┌─────────────────────────────────────────────────────────┐
│  Application Layer (SharpShark.Application)             │
│  - CaptureOrchestrator, BatchDispatcher                 │
│  - 비즈니스 흐름 조율                                    │
└───────────────────────────┬─────────────────────────────┘
                            │ 의존
                            ▼
┌─────────────────────────────────────────────────────────┐
│  Domain Layer (SharpShark.Domain)                       │
│  - CapturedPacket, ProtocolNode                         │
│  - IProtocolDecoder, ICaptureService (추상화)           │
└───────────────────────────┬─────────────────────────────┘
                            ▲ 구현
                            │
┌─────────────────────────────────────────────────────────┐
│  Infrastructure Layer (SharpShark.Infra.*)              │
│  - SharpPcap 어댑터, PacketDotNet 어댑터                │
│  - 디코더 구현체, 로깅 구현                              │
└─────────────────────────────────────────────────────────┘
```

### 2.2 각 계층의 책임

#### 2.2.1 Presentation Layer (SharpShark.UI)

- WPF View(XAML) 및 코드비하인드
- ViewModel (MVVM)
- 컨버터, 비헤이비어
- UI 스레드에서만 동작
- **의존 가능 대상:** Application Layer

#### 2.2.2 Application Layer (SharpShark.Application)

- 유스케이스 실행 흐름 조율
- 캡처 시작/정지 명령 처리
- 배치 큐 관리
- 도메인 객체와 인프라 간 중재
- **의존 가능 대상:** Domain Layer

#### 2.2.3 Domain Layer (SharpShark.Domain)

- 핵심 도메인 모델 (`CapturedPacket`, `ProtocolNode`, `CaptureSession`)
- 인터페이스/추상화 (`IProtocolDecoder`, `ICaptureService`, `IPacketRepository`)
- 외부 의존성 없음 (.NET 표준 라이브러리만 사용)
- **의존 가능 대상:** 없음 (가장 깊은 계층)

#### 2.2.4 Infrastructure Layer (SharpShark.Infra.*)

- Domain의 인터페이스 구현체
- SharpPcap을 통한 실제 패킷 캡처
- PacketDotNet을 통한 프로토콜 파싱
- 파일 시스템, 로깅 등 외부 시스템 연동
- **의존 가능 대상:** Domain Layer
- **세부 분할:**
  - `SharpShark.Infra.Capture` — SharpPcap 래핑
  - `SharpShark.Infra.Parsing` — PacketDotNet 래핑 + 디코더
  - `SharpShark.Infra.Logging` — Serilog 설정 (Phase 1)

### 2.3 의존성 그래프

```
SharpShark.UI ──────────► SharpShark.Application
                                 │
                                 ▼
                          SharpShark.Domain
                                 ▲
                                 │
                  ┌──────────────┼──────────────┐
                  │              │              │
        Infra.Capture   Infra.Parsing   Infra.Logging
```

**중요:** Domain은 어떤 외부 라이브러리에도 의존하지 않는다. SharpPcap이나 PacketDotNet 타입이 Domain 계층에 노출되어선 안 된다.

---

## 3. 프로젝트 구조 (.NET 솔루션)

### 3.1 솔루션 파일 구조

```
SharpShark.sln
├── src/
│   ├── SharpShark.Domain/              (.NET 8 클래스 라이브러리)
│   │   ├── Capture/
│   │   │   ├── CapturedPacket.cs
│   │   │   ├── CaptureSession.cs
│   │   │   └── CaptureState.cs
│   │   ├── Protocols/
│   │   │   ├── ProtocolNode.cs
│   │   │   └── ProtocolField.cs
│   │   └── Abstractions/
│   │       ├── ICaptureService.cs
│   │       ├── IProtocolDecoder.cs
│   │       └── INetworkInterfaceProvider.cs
│   │
│   ├── SharpShark.Application/         (.NET 8 클래스 라이브러리)
│   │   ├── Capture/
│   │   │   ├── CaptureOrchestrator.cs
│   │   │   └── PacketBatchQueue.cs
│   │   └── Parsing/
│   │       └── ProtocolTreeBuilder.cs
│   │
│   ├── SharpShark.Infra.Capture/       (.NET 8 클래스 라이브러리)
│   │   ├── SharpPcapCaptureService.cs
│   │   └── SharpPcapInterfaceProvider.cs
│   │
│   ├── SharpShark.Infra.Parsing/       (.NET 8 클래스 라이브러리)
│   │   ├── Decoders/
│   │   │   ├── EthernetDecoder.cs
│   │   │   ├── IPv4Decoder.cs
│   │   │   ├── TcpDecoder.cs
│   │   │   ├── UdpDecoder.cs
│   │   │   ├── IcmpDecoder.cs
│   │   │   └── ArpDecoder.cs
│   │   └── DecoderRegistry.cs
│   │
│   └── SharpShark.UI/                  (.NET 8 WPF 애플리케이션)
│       ├── App.xaml / App.xaml.cs
│       ├── Views/
│       │   ├── MainWindow.xaml
│       │   ├── InterfacePickerDialog.xaml
│       │   └── ...
│       ├── ViewModels/
│       │   ├── MainViewModel.cs
│       │   ├── PacketListViewModel.cs
│       │   └── ProtocolTreeViewModel.cs
│       └── Common/
│           ├── MVVM/
│           │   ├── ViewModelBase.cs
│           │   └── RelayCommand.cs
│           └── Converters/
│
├── tests/
│   ├── SharpShark.Domain.Tests/
│   ├── SharpShark.Application.Tests/
│   └── SharpShark.Infra.Parsing.Tests/
│
├── docs/                                (문서 산출물 보관)
├── .editorconfig
├── .gitignore
├── LICENSE
├── THIRD_PARTY_NOTICES.md
└── README.md
```

### 3.2 NuGet 의존성 매트릭스

| 프로젝트 | 의존 패키지 |
|----------|-------------|
| Domain | (없음 — .NET 표준만) |
| Application | Domain |
| Infra.Capture | Domain, **SharpPcap** |
| Infra.Parsing | Domain, **PacketDotNet** |
| Infra.Logging | Domain, **Serilog**, **Serilog.Sinks.File** |
| UI | Application, Infra.*, **Microsoft.Extensions.DependencyInjection** |
| Tests | xUnit, **Shouldly**, Moq |

---

## 4. 핵심 도메인 모델

### 4.1 CapturedPacket

캡처된 패킷 한 건을 표현하는 불변 객체.

```csharp
namespace SharpShark.Domain.Capture;

public sealed record CapturedPacket
{
    public int Number { get; init; }              // 캡처 순번 (1-based)
    public TimeSpan RelativeTime { get; init; }   // 캡처 시작 기준 상대 시간
    public DateTime CapturedAt { get; init; }     // 절대 시각 (UTC)
    public byte[] RawData { get; init; }          // 원본 바이트 (read-only ReadOnlyMemory<byte>도 고려)
    public int Length => RawData.Length;
    public LinkLayerType LinkLayer { get; init; } // Ethernet, Loopback 등
}
```

**설계 결정:**
- `record`로 정의하여 불변성과 값 의미론 확보.
- 파싱된 트리는 별도 저장하지 않는다 (지연 파싱 — UI에서 선택될 때만 파싱).
- `RawData`는 `byte[]`로 시작하되, 메모리 최적화가 필요하면 `ReadOnlyMemory<byte>`로 전환.

### 4.2 ProtocolNode

프로토콜 트리의 노드.

```csharp
namespace SharpShark.Domain.Protocols;

public sealed class ProtocolNode
{
    public string Name { get; init; }              // 예: "Internet Protocol v4"
    public string Summary { get; init; }           // 예: "Src: ..., Dst: ..."
    public IReadOnlyList<ProtocolField> Fields { get; init; }
    public IReadOnlyList<ProtocolNode> Children { get; init; }
    public bool IsMalformed { get; init; }         // 손상 표시 (NFR-021)
    public Range RawDataRange { get; init; }       // Phase 2 Hex 뷰 연동용
}

public sealed record ProtocolField(string Name, string Value, string? Description = null);
```

### 4.3 CaptureSession

진행 중이거나 종료된 캡처 세션.

```csharp
namespace SharpShark.Domain.Capture;

public sealed class CaptureSession
{
    public Guid Id { get; }
    public DateTime StartedAt { get; }
    public DateTime? StoppedAt { get; private set; }
    public string InterfaceName { get; }
    public CaptureState State { get; private set; }
    
    private readonly List<CapturedPacket> _packets = new();
    public IReadOnlyList<CapturedPacket> Packets => _packets;
    
    public void AddBatch(IEnumerable<CapturedPacket> batch) { ... }
    public void Stop() { ... }
    public void Clear() { ... }
}

public enum CaptureState { Idle, Capturing, Paused, Stopped }
```

### 4.4 추상화 인터페이스 (Domain.Abstractions)

```csharp
public interface ICaptureService
{
    event EventHandler<CapturedPacket> PacketCaptured;
    void Start(string interfaceName);
    void Stop();
    bool IsCapturing { get; }
}

public interface IProtocolDecoder
{
    string ProtocolName { get; }
    bool CanDecode(byte[] data, int offset, ProtocolContext context);
    ProtocolNode Decode(byte[] data, int offset, ProtocolContext context);
}

public interface INetworkInterfaceProvider
{
    IReadOnlyList<NetworkInterfaceInfo> GetAvailableInterfaces();
}
```

---

## 5. 데이터 흐름 및 스레딩 모델

### 5.1 스레드 구성

본 시스템은 3개의 논리적 스레드/스레드 풀을 사용한다.

| 스레드 | 역할 | 소스 |
|--------|------|------|
| 캡처 스레드 | Npcap 콜백 처리 (`OnPacketArrival`) | SharpPcap이 제공 |
| 배치 디스패처 | 100ms 주기로 큐 → UI 마샬링 | `System.Timers.Timer` |
| UI 스레드 | DataGrid/TreeView 업데이트 | WPF Dispatcher |

### 5.2 패킷의 일생 (Lifecycle)

```
[1] Npcap이 NIC에서 패킷 캡처
    └─► SharpPcap의 OnPacketArrival 이벤트 발생 (캡처 스레드)
         │
[2] CaptureService가 CapturedPacket 객체 생성
    └─► (필요 시 즉시 1차 메타데이터 추출: 프로토콜명, src/dst, length)
         │
[3] ConcurrentQueue<CapturedPacket>에 enqueue
    └─► 캡처 스레드는 여기서 끝. 다음 패킷 처리.
         │
[4] 배치 디스패처 Timer가 100ms마다 깨어남
    └─► 큐에서 최대 N개 (예: 500개) 꺼내 배치 생성
         │
[5] Dispatcher.BeginInvoke로 UI 스레드에 전달
    │
[6] UI 스레드: PacketListViewModel이 ObservableCollection에 일괄 추가
    └─► DataGrid 가상화로 화면에 반영
         │
[7] 사용자가 패킷 클릭 시
    └─► ProtocolTreeBuilder가 RawData를 파싱 (UI 스레드 또는 백그라운드)
         └─► ProtocolNode 트리를 TreeView에 바인딩
```

### 5.3 핵심 설계 결정

#### 5.3.1 지연 파싱 (Lazy Parsing)

- **결정:** 캡처 시점에는 트리 전체를 파싱하지 않고 메타데이터(프로토콜명, src/dst, length, Info)만 추출.
- **이유:** 초당 수천 건의 패킷을 모두 파싱하면 메모리·CPU 부담. 사용자가 보는 패킷은 일부.
- **트리거:** 패킷이 선택되면 그 시점에 파싱.

#### 5.3.2 배치 UI 업데이트

- **결정:** 캡처 즉시 UI에 추가하지 않고, 100ms 주기로 묶어서 전달.
- **이유:** WPF의 `ObservableCollection.Add`는 UI 갱신을 트리거. 초당 1,000번 호출하면 UI 락업.
- **구현:** `System.Threading.Channels` 또는 `ConcurrentQueue` + `Timer`.

#### 5.3.3 백프레셔 (Backpressure)

- **결정:** UI가 따라잡지 못할 경우 큐의 상한선(예: 10,000)을 두고, 초과 시 가장 오래된 항목 폐기 또는 통계만 갱신.
- **Phase 1 처리:** 단순히 큐 크기를 모니터링하고, 상태바에 "Drops: N" 표시 (Phase 2 이후 정교화).

### 5.4 동시성 안전성

| 자원 | 접근 스레드 | 안전성 메커니즘 |
|------|-------------|-----------------|
| `ConcurrentQueue<CapturedPacket>` | 캡처 스레드 (W), 배치 디스패처 (R) | 내장 thread-safe |
| `CaptureSession._packets` | 배치 디스패처 (W via Dispatcher), UI 스레드 (R) | UI 스레드 단일 접근으로 보장 |
| `ObservableCollection` | UI 스레드만 | WPF의 단일 스레드 어피니티 |
| `CaptureSession.State` | 캡처 스레드 (W), UI 스레드 (R) | `volatile` 또는 `Interlocked` |

---

## 6. 의존성 주입 (DI) 구성

### 6.1 컨테이너 선택

**Microsoft.Extensions.DependencyInjection** 사용. ASP.NET Core와 동일한 기본 DI 컨테이너로, 무료/표준이며 학습 비용이 낮다.

### 6.2 등록 구조

```csharp
// App.xaml.cs
private static IServiceProvider ConfigureServices()
{
    var services = new ServiceCollection();
    
    // Infrastructure
    services.AddSingleton<INetworkInterfaceProvider, SharpPcapInterfaceProvider>();
    services.AddSingleton<ICaptureService, SharpPcapCaptureService>();
    
    // Decoders — 한 번만 등록하면 자동 발견 가능
    services.AddSingleton<IProtocolDecoder, EthernetDecoder>();
    services.AddSingleton<IProtocolDecoder, IPv4Decoder>();
    services.AddSingleton<IProtocolDecoder, TcpDecoder>();
    services.AddSingleton<IProtocolDecoder, UdpDecoder>();
    services.AddSingleton<IProtocolDecoder, IcmpDecoder>();
    services.AddSingleton<IProtocolDecoder, ArpDecoder>();
    services.AddSingleton<DecoderRegistry>();
    
    // Application
    services.AddSingleton<CaptureOrchestrator>();
    services.AddSingleton<PacketBatchQueue>();
    services.AddTransient<ProtocolTreeBuilder>();
    
    // ViewModels
    services.AddSingleton<MainViewModel>();
    services.AddTransient<PacketListViewModel>();
    services.AddTransient<ProtocolTreeViewModel>();
    
    // Logging (Phase 1 기본 설정)
    services.AddSerilog(...);
    
    return services.BuildServiceProvider();
}
```

### 6.3 수명(Lifetime) 가이드

| 객체 | 수명 | 이유 |
|------|------|------|
| ICaptureService | Singleton | 캡처 세션은 앱 당 1개 |
| IProtocolDecoder | Singleton | 상태 없음, 재사용 가능 |
| MainViewModel | Singleton | 메인 윈도우에 1:1 대응 |
| 다이얼로그 ViewModel | Transient | 매번 새 인스턴스 |
| ProtocolTreeBuilder | Transient | 가벼움, 상태 격리 |

---

## 7. 메모리 관리 전략

### 7.1 메모리 사용 목표 (NFR-001)

- 100,000 패킷 보관 시 1GB 이하

### 7.2 패킷당 추정 메모리

| 필드 | 크기 |
|------|------|
| RawData (평균 500바이트 가정) | 500 B |
| 메타데이터 (Number, Time 등) | 약 100 B |
| 객체 헤더, 패딩 | 약 40 B |
| **패킷당 합계** | **약 640 B** |
| **100,000 패킷** | **약 64 MB** |

수치상 1GB 한도는 충분히 여유롭다. 단, 다음 시나리오에서 메모리가 빠르게 증가할 수 있으므로 주의:

- 대용량 패킷 (Jumbo Frame, 9KB) 비율이 높을 때
- 파싱된 ProtocolNode 트리를 캐싱할 때 (현재는 지연 파싱으로 회피)

### 7.3 GC 부담 줄이기

- 캡처 핫 패스에서 LINQ 체이닝, 박싱, 불필요한 문자열 생성 금지
- `ArrayPool<byte>.Shared`를 사용한 임시 버퍼 풀링 (Phase 2 이후 최적화)
- `byte[]`를 `ReadOnlyMemory<byte>`로 점진적 교체 검토

### 7.4 상한선 정책 (Phase 1)

- 누적 패킷 수가 200,000을 초과하면 사용자에게 경고 표시.
- Phase 3의 pcap 저장 기능 도입 후 디스크 스풀링 검토.

---

## 8. 확장성 설계 (플러그인 디코더)

### 8.1 IProtocolDecoder 패턴

새 프로토콜 추가 시 다음 단계만 수행한다 (NFR-031):

1. `IProtocolDecoder`를 구현하는 클래스 작성
2. DI 컨테이너에 등록 (한 줄)
3. 기존 코드 수정 없음

### 8.2 DecoderRegistry의 역할

```csharp
public sealed class DecoderRegistry
{
    private readonly IReadOnlyList<IProtocolDecoder> _decoders;
    
    public DecoderRegistry(IEnumerable<IProtocolDecoder> decoders)
    {
        _decoders = decoders.ToList();
    }
    
    public IProtocolDecoder? FindDecoderFor(byte[] data, int offset, ProtocolContext ctx)
        => _decoders.FirstOrDefault(d => d.CanDecode(data, offset, ctx));
}
```

`ProtocolContext`는 상위 계층의 정보를 하위 디코더에 전달한다 (예: IPv4의 Protocol 필드 값을 TCP/UDP 디코더가 활용).

### 8.3 디코더 체이닝

```
[bytes] ──► EthernetDecoder
                │
                ▼ (EtherType=0x0800 → 다음은 IPv4)
            IPv4Decoder
                │
                ▼ (Protocol=6 → 다음은 TCP)
            TcpDecoder
                │
                ▼
            (페이로드는 식별 불가 → "Data" 노드)
```

각 디코더는 자신의 헤더만 파싱하고, 페이로드의 시작 오프셋과 힌트(Context)를 다음 디코더에 넘긴다.

---

## 9. 로깅 및 진단

### 9.1 Serilog 구성 (Phase 1)

| 항목 | 설정 |
|------|------|
| 출력 1 | 콘솔 (디버그 빌드에서만) |
| 출력 2 | 파일 `%LOCALAPPDATA%/SharpShark/logs/log-.txt`, 일별 롤링, 7일 보존 |
| 최소 레벨 | Information (운영), Debug (개발) |
| 구조화 로깅 | `Log.Information("Captured {Count} packets in {Elapsed}ms", count, elapsed);` |

### 9.2 로그 이벤트 카테고리 (NFR-032)

| 카테고리 | 예시 |
|----------|------|
| 캡처 라이프사이클 | "Capture started on {InterfaceName}", "Capture stopped, {Count} packets" |
| 파싱 오류 | "Failed to decode packet {Number}: {Exception}" |
| 성능 경고 | "Queue backlog exceeded {Threshold}" |
| 예외 | 모든 unhandled exception |

---

## 10. 비기능 요구사항 대응표

| NFR | 아키텍처적 대응 |
|-----|-----------------|
| NFR-001 (패킷 처리율) | 5.2 배치 디스패처, 5.3.1 지연 파싱, 7.3 GC 부담 감소 |
| NFR-002 (UI 응답성) | 5.1 스레드 분리, 5.3.2 배치 업데이트 |
| NFR-020 (장시간 안정성) | 7.4 상한선 정책, 9. 로깅으로 진단 |
| NFR-021 (예외 처리) | 4.2 `ProtocolNode.IsMalformed`, 9.2 파싱 오류 로깅 |
| NFR-030 (코드 품질) | 2.1 계층 분리로 테스트 용이성 확보 |
| NFR-031 (확장성) | 8. 플러그인 디코더 |
| NFR-032 (로깅) | 9. Serilog 구성 |

---

## 11. 미결정 사항 (Open Questions)

| ID | 항목 | 결정 시점 |
|----|------|-----------|
| Q1 | `byte[]` vs `ReadOnlyMemory<byte>` 도입 시점 | Phase 1.1.6 프로파일링 후 |
| Q2 | 배치 디스패처 주기 (100ms 적정 여부) | Phase 1.1.6 성능 테스트 후 |
| Q3 | 메모리 상한 초과 시 정책 (경고만 vs 자동 폐기) | Phase 1.1.6에서 결정 |
| Q4 | 파싱 작업의 백그라운드 스레드 분리 여부 | Phase 1.1.6에서 결정 |

---

## 12. 변경 이력

| 버전 | 일자 | 변경 내용 | 작성자 |
|------|------|-----------|--------|
| v1.0 | 2026-05-15 | 최초 작성. 4계층 구조, 스레딩 모델, DI 구성 정의 | 대전싸피 |
