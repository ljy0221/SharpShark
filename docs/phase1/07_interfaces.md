# 클래스/모듈 인터페이스 명세서 (Interface Specification)

**프로젝트명:** SharpShark — C#/WPF 기반 네트워크 패킷 분석기

**문서 버전:** v1.0
**작성일:** 2026-05-15
**작성자:** 대전싸피
**문서 상태:** Draft
**관련 문서:** 02_srs.md, 06_architecture.md

---

## 1. 개요

### 1.1 목적

본 문서는 SharpShark의 핵심 인터페이스와 도메인 모델의 **계약(Contract)** 을 정의한다. 각 멤버에 대해 다음을 명시한다:

- 시그니처 (반환 타입, 매개변수)
- 사전 조건 (Preconditions)
- 사후 조건 (Postconditions)
- 던지는 예외 (Throws)
- 스레드 안전성 (Thread Safety)
- 부수효과 (Side Effects)

본 문서는 구현 코드의 XML 주석으로 그대로 옮겨질 것을 전제로 작성한다.

### 1.2 적용 범위

Phase 1에서 정의되는 인터페이스와 핵심 도메인 모델만 다룬다. Phase 2 이후 추가되는 인터페이스(`IDisplayFilter`, `IPcapWriter` 등)는 해당 Phase 착수 시 본 문서에 추가한다.

### 1.3 표기 규약

- 네임스페이스 접두사 `SharpShark.`는 생략한다.
- `nullable reference types`를 활성화한 .NET 8 기준으로 작성하며, `?`는 nullable을 의미한다.
- 비동기 메서드는 본 Phase 1에서는 거의 사용하지 않는다 (캡처 콜백 기반).

### 1.4 인터페이스 목록

| ID | 인터페이스/클래스 | 계층 | 역할 |
|----|------------------|------|------|
| IF-01 | `ICaptureService` | Domain | 패킷 캡처 추상화 |
| IF-02 | `INetworkInterfaceProvider` | Domain | NIC 목록 조회 |
| IF-03 | `IProtocolDecoder` | Domain | 단일 프로토콜 디코더 추상화 |
| IF-04 | `CapturedPacket` | Domain | 캡처된 패킷 (도메인 모델) |
| IF-05 | `ProtocolNode` / `ProtocolField` | Domain | 프로토콜 트리 노드 |
| IF-06 | `CaptureSession` | Domain | 캡처 세션 집계 |
| IF-07 | `NetworkInterfaceInfo` | Domain | NIC 정보 DTO |
| IF-08 | `ProtocolContext` | Domain | 디코더 체이닝 컨텍스트 |
| IF-09 | `CaptureOrchestrator` | Application | 캡처 라이프사이클 조율 |
| IF-10 | `PacketBatchQueue` | Application | 캡처-UI 간 배치 큐 |
| IF-11 | `ProtocolTreeBuilder` | Application | 패킷 → 트리 빌드 |
| IF-12 | `DecoderRegistry` | Application | 디코더 체인 조회 |

---

## 2. Domain 계층

### 2.1 IF-01 — ICaptureService

**파일:** `SharpShark.Domain/Abstractions/ICaptureService.cs`

```csharp
namespace SharpShark.Domain.Abstractions;

public interface ICaptureService : IDisposable
{
    event EventHandler<CapturedPacket>? PacketCaptured;
    event EventHandler<CaptureErrorEventArgs>? ErrorOccurred;
    
    bool IsCapturing { get; }
    string? ActiveInterfaceName { get; }
    
    void Start(string interfaceName);
    void Stop();
}

public sealed record CaptureErrorEventArgs(string Message, Exception? Inner);
```

#### 멤버 계약

**`PacketCaptured` 이벤트**
- **발생 시점:** Npcap이 NIC에서 패킷을 수신한 직후
- **스레드:** **백그라운드 (캡처) 스레드**에서 raise됨. 핸들러는 짧게 끝내야 한다.
- **순서 보장:** 캡처된 순서대로 raise되지만, 멀티 NIC가 아니므로 단순 순차이다.

**`ErrorOccurred` 이벤트**
- **발생 시점:** Npcap 호출 실패, 인터페이스 분실 등 복구 불가 오류 시
- **사후:** 이벤트 후 `IsCapturing`은 `false`로 전환된다.

**`IsCapturing` 속성**
- **스레드 안전성:** 다중 스레드 읽기 안전 (`volatile bool` 또는 `Interlocked` 사용)

**`Start(string interfaceName)` 메서드**
- **사전 조건:**
  - `interfaceName`은 null/빈 문자열이 아니어야 한다.
  - `IsCapturing == false` 이어야 한다.
  - Npcap 드라이버가 사용 가능해야 한다.
- **사후 조건:**
  - `IsCapturing == true`
  - `ActiveInterfaceName == interfaceName`
- **던지는 예외:**
  - `ArgumentException` — `interfaceName`이 null/빈 문자열인 경우
  - `InvalidOperationException` — 이미 캡처 중인 경우
  - `CaptureException` — 인터페이스를 열 수 없거나 권한이 부족한 경우 (커스텀 예외)
- **스레드 안전성:** UI 스레드 또는 단일 호출자에서만 호출. 동시 호출 미지원.

**`Stop()` 메서드**
- **사전 조건:** 없음 (안전한 멱등 호출)
- **사후 조건:** `IsCapturing == false`, `ActiveInterfaceName == null`
- **던지는 예외:** 없음 (내부 예외는 로그만 남기고 삼킴)
- **부수효과:** Npcap 드라이버 자원 해제

**`Dispose()`**
- 호출 시 자동으로 `Stop()` 수행 후 모든 자원 해제

---

### 2.2 IF-02 — INetworkInterfaceProvider

**파일:** `SharpShark.Domain/Abstractions/INetworkInterfaceProvider.cs`

```csharp
public interface INetworkInterfaceProvider
{
    IReadOnlyList<NetworkInterfaceInfo> GetAvailableInterfaces();
}
```

#### 계약

**`GetAvailableInterfaces()`**
- **반환:** 현재 머신에서 캡처 가능한 모든 NIC. 빈 컬렉션도 정상.
- **던지는 예외:**
  - `NpcapNotInstalledException` — Npcap 드라이버 부재 시 (커스텀)
- **호출 비용:** 가벼움. 사용자가 새로고침 누를 때마다 호출 가능.
- **스레드 안전성:** 호출 가능. 내부적으로 락 또는 비공유.

---

### 2.3 IF-03 — IProtocolDecoder

**파일:** `SharpShark.Domain/Abstractions/IProtocolDecoder.cs`

```csharp
public interface IProtocolDecoder
{
    string ProtocolName { get; }
    int Priority { get; }
    
    bool CanDecode(ReadOnlySpan<byte> data, ProtocolContext context);
    ProtocolNode Decode(ReadOnlySpan<byte> data, ProtocolContext context);
}
```

#### 계약

**`ProtocolName` 속성**
- **반환:** 사용자에게 표시될 프로토콜명 (예: `"TCP"`, `"Ethernet II"`)
- **불변성:** 인스턴스 수명 동안 변하지 않는다.

**`Priority` 속성**
- **반환:** 같은 컨텍스트에서 여러 디코더가 매칭될 때 우선순위 (높을수록 먼저)
- **권장 범위:** 0~1000. 기본 100.

**`CanDecode(ReadOnlySpan<byte> data, ProtocolContext context)` 메서드**
- **반환:** `data`를 본 디코더가 처리 가능하면 `true`
- **판단 기준:**
  - `context`의 상위 프로토콜 힌트 (예: IPv4의 Protocol 필드)
  - 데이터의 매직 넘버 또는 패턴
- **사전 조건:** `data`는 비어 있을 수 있다 (구현은 이 경우 `false`만 반환).
- **던지는 예외:** 없음 (검사 메서드이므로 예외 대신 `false` 반환)
- **부수효과:** 없음. **순수 함수**여야 한다.

**`Decode(ReadOnlySpan<byte> data, ProtocolContext context)` 메서드**
- **사전 조건:** `CanDecode`가 `true`를 반환했어야 한다.
- **반환:** 파싱된 `ProtocolNode`. 손상된 부분이 있으면 `IsMalformed=true`로 표시.
- **던지는 예외:**
  - `ArgumentException` — `data`가 디코더가 요구하는 최소 길이보다 짧은 경우 (단, 가능하면 `IsMalformed`로 처리하는 게 권장됨)
- **부수효과:** 없음. **순수 함수**여야 한다.

#### 구현 가이드

- 디코더는 상태를 가지지 않는다 (Stateless). Singleton으로 등록 가능.
- `byte[]` 대신 `ReadOnlySpan<byte>`를 받아 zero-allocation을 추구한다.
- 손상된 패킷은 예외 대신 `ProtocolNode.IsMalformed=true`로 표현 (NFR-021).

---

### 2.4 IF-04 — CapturedPacket

**파일:** `SharpShark.Domain/Capture/CapturedPacket.cs`

```csharp
public sealed record CapturedPacket
{
    public required int Number { get; init; }
    public required TimeSpan RelativeTime { get; init; }
    public required DateTime CapturedAtUtc { get; init; }
    public required byte[] RawData { get; init; }
    public required LinkLayerType LinkLayer { get; init; }
    
    public int Length => RawData.Length;
    
    public PacketSummary? Summary { get; init; }
}

public sealed record PacketSummary(
    string Source,
    string Destination,
    string ProtocolName,
    string Info);

public enum LinkLayerType { Ethernet, Loopback, Unknown }
```

#### 멤버 계약

| 멤버 | 제약 |
|------|------|
| `Number` | 1 이상. 캡처 세션 내에서 유일하고 단조 증가. |
| `RelativeTime` | 0 이상. 캡처 시작 시각 기준. |
| `CapturedAtUtc` | UTC 시각. `DateTimeKind.Utc` 보장. |
| `RawData` | null 불가. 길이 ≥ 0. |
| `LinkLayer` | 캡처 시점의 NIC 유형. |
| `Summary` | 캡처 시 1차 추출된 요약. null일 수 있음 (메모리 압박 시 비워둠). |

#### 동등성 (Equality)

- `record`이지만 `RawData`는 배열 참조 비교가 기본이라 두 객체가 같은 바이트를 가져도 `==`는 `false`일 수 있다.
- **권장:** `Number` 또는 `Id`로 비교. `==` 직접 사용 자제.

#### 스레드 안전성

- 모든 멤버가 `init`-only로 **불변(Immutable)**. 다중 스레드 읽기 안전.

---

### 2.5 IF-05 — ProtocolNode / ProtocolField

**파일:** `SharpShark.Domain/Protocols/ProtocolNode.cs`

```csharp
public sealed class ProtocolNode
{
    public required string Name { get; init; }
    public string? Summary { get; init; }
    public required IReadOnlyList<ProtocolField> Fields { get; init; }
    public required IReadOnlyList<ProtocolNode> Children { get; init; }
    public bool IsMalformed { get; init; }
    public required Range RawDataRange { get; init; }
}

public sealed record ProtocolField(
    string Name,
    string Value,
    Range? RawRange = null,
    string? Description = null);
```

#### 계약

**`ProtocolNode.Name`**
- 사용자에게 보이는 프로토콜명. 예: `"Internet Protocol v4"`

**`ProtocolNode.Summary`**
- TreeView의 노드 표시용 한 줄 요약. 예: `"Src: 192.168.0.1, Dst: 8.8.8.8"`
- null이면 `Name`만 표시.

**`ProtocolNode.Fields`**
- 본 노드의 직접 필드 (TTL, Flags 등). 빈 리스트 가능.

**`ProtocolNode.Children`**
- 상위 프로토콜의 페이로드를 파싱한 하위 계층. 빈 리스트 가능.

**`ProtocolNode.IsMalformed`**
- true이면 트리 표시 시 "Malformed Packet" 라벨 추가 (NFR-021).

**`ProtocolNode.RawDataRange`**
- 본 노드가 차지하는 원본 바이트의 범위. Phase 2 Hex 뷰 연동용.
- Phase 1에서는 표시에 사용하지 않지만 디코더가 반드시 채워야 한다.

#### 불변성

- 트리 전체가 불변. 한 번 빌드되면 변경 불가.

---

### 2.6 IF-06 — CaptureSession

**파일:** `SharpShark.Domain/Capture/CaptureSession.cs`

```csharp
public sealed class CaptureSession
{
    public Guid Id { get; }
    public DateTime StartedAtUtc { get; }
    public DateTime? StoppedAtUtc { get; private set; }
    public string InterfaceName { get; }
    public CaptureState State { get; private set; }
    public int TotalPacketCount { get; private set; }
    public int DroppedPacketCount { get; private set; }
    
    private readonly List<CapturedPacket> _packets;
    public IReadOnlyList<CapturedPacket> Packets => _packets;
    
    public CaptureSession(string interfaceName);
    
    public void AppendBatch(IReadOnlyList<CapturedPacket> batch);
    public void MarkStopped();
    public void Clear();
    public void IncrementDropped(int count);
}

public enum CaptureState { Idle, Capturing, Paused, Stopped }
```

#### 메서드 계약

**`AppendBatch`**
- **사전 조건:** `State == Capturing` 또는 `Paused`
- **사후 조건:** `Packets`에 배치 추가, `TotalPacketCount` 증가
- **스레드 안전성:** **UI 스레드에서만 호출**. 내부에 락 없음.
- **던지는 예외:**
  - `InvalidOperationException` — `Stopped` 상태에서 호출 시

**`MarkStopped`**
- **사후 조건:** `State == Stopped`, `StoppedAtUtc != null`
- 멱등(idempotent): 이미 Stopped면 무시.

**`Clear`**
- **사전 조건:** `State != Capturing` (FR-013 명세)
- **사후 조건:** `Packets`가 비고, `TotalPacketCount == 0`
- **던지는 예외:**
  - `InvalidOperationException` — 캡처 중 호출 시

**`IncrementDropped`**
- 큐 백프레셔로 폐기된 패킷 수 추적용.

---

### 2.7 IF-07 — NetworkInterfaceInfo

**파일:** `SharpShark.Domain/Capture/NetworkInterfaceInfo.cs`

```csharp
public sealed record NetworkInterfaceInfo
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public string? MacAddress { get; init; }
    public string? IPv4Address { get; init; }
    public string? IPv6Address { get; init; }
    public bool IsUp { get; init; }
    public bool IsLoopback { get; init; }
}
```

전체가 불변 DTO. UI 표시용으로만 사용.

---

### 2.8 IF-08 — ProtocolContext

**파일:** `SharpShark.Domain/Protocols/ProtocolContext.cs`

```csharp
public sealed class ProtocolContext
{
    public LinkLayerType LinkLayer { get; init; }
    public string? ParentProtocolName { get; init; }
    public int? NextProtocolHint { get; init; }  // 예: IPv4 Protocol 필드값
    public int Depth { get; init; }              // 재귀 깊이 (스택 오버플로 방지)
    
    public ProtocolContext WithNext(string parentName, int? hint)
        => new() { LinkLayer = LinkLayer, ParentProtocolName = parentName,
                   NextProtocolHint = hint, Depth = Depth + 1 };
}
```

#### 계약

- `Depth`가 일정 값(예: 16) 초과 시 디코더 체인을 종료하고 "Data" 노드 처리.
- 불변. `WithNext`로 새 인스턴스 반환.

---

## 3. Application 계층

### 3.1 IF-09 — CaptureOrchestrator

**파일:** `SharpShark.Application/Capture/CaptureOrchestrator.cs`

```csharp
public sealed class CaptureOrchestrator : IDisposable
{
    public CaptureSession? CurrentSession { get; }
    public event EventHandler<CaptureSession>? SessionStarted;
    public event EventHandler<CaptureSession>? SessionStopped;
    
    public CaptureOrchestrator(
        ICaptureService captureService,
        PacketBatchQueue queue,
        INetworkInterfaceProvider interfaceProvider);
    
    public IReadOnlyList<NetworkInterfaceInfo> GetInterfaces();
    public void StartCapture(string interfaceName);
    public void StopCapture();
    public void ClearSession();
}
```

#### 책임

- ICaptureService의 raw 이벤트를 받아 `CapturedPacket` 메타데이터를 채우고 `PacketBatchQueue`에 넣는다.
- 캡처 세션의 라이프사이클을 조율한다.

#### 메서드 계약

**`StartCapture(string interfaceName)`**
- **사전 조건:** `CurrentSession == null` 또는 `Stopped` 상태
- **사후 조건:** 새 `CaptureSession`이 생성되고 `State == Capturing`
- **던지는 예외:** 하위 `ICaptureService`의 예외를 그대로 전파

**`StopCapture()`**
- **사후 조건:** `CurrentSession.State == Stopped`
- 멱등 호출 가능.

**`ClearSession()`**
- **사전 조건:** 캡처 중이 아님 (FR-013)
- `CurrentSession`을 비우거나 null로 전환.

---

### 3.2 IF-10 — PacketBatchQueue

**파일:** `SharpShark.Application/Capture/PacketBatchQueue.cs`

```csharp
public sealed class PacketBatchQueue : IDisposable
{
    public int Capacity { get; }
    public int Count { get; }
    public event EventHandler<IReadOnlyList<CapturedPacket>>? BatchReady;
    
    public PacketBatchQueue(int capacity = 10_000, TimeSpan? flushInterval = null);
    
    public bool TryEnqueue(CapturedPacket packet);
    public void FlushNow();
    public void Start();
    public void Stop();
}
```

#### 책임

- 캡처 스레드에서 `TryEnqueue`로 패킷을 받고
- 내부 Timer(`flushInterval`, 기본 100ms)가 깨어날 때마다 큐의 패킷을 모아 `BatchReady` 이벤트로 발행

#### 메서드 계약

**`TryEnqueue(CapturedPacket packet)`**
- **반환:** 큐가 가득 차면 `false`, 정상 추가 시 `true`
- **스레드 안전성:** 다중 생산자 안전 (내부 `ConcurrentQueue`)
- **부수효과:** false 반환 시 호출자가 dropped count를 증가시킬 책임.

**`BatchReady` 이벤트**
- **발생 스레드:** Timer 콜백 스레드 (UI 스레드 아님)
- **구독자 책임:** UI 갱신 필요 시 `Dispatcher.Invoke`로 마샬링
- **배치 크기:** 큐에 쌓인 만큼. 최대 `Capacity`.

**`FlushNow()`**
- 강제 비움. 캡처 정지 시점에 호출하여 큐의 잔여 패킷을 흘려보낸다.

---

### 3.3 IF-11 — ProtocolTreeBuilder

**파일:** `SharpShark.Application/Parsing/ProtocolTreeBuilder.cs`

```csharp
public sealed class ProtocolTreeBuilder
{
    public ProtocolTreeBuilder(DecoderRegistry registry);
    
    public ProtocolNode Build(CapturedPacket packet);
}
```

#### 책임

- `CapturedPacket`을 받아 디코더 체인을 따라 `ProtocolNode` 트리 빌드.
- 상위 디코더가 `NextProtocolHint`를 통해 하위에 컨텍스트 전달.

#### 메서드 계약

**`Build(CapturedPacket packet)`**
- **반환:** 항상 최상위 "Frame" 노드 (자식으로 Ethernet 등 포함)
- **예외:** 모든 파싱 예외는 내부에서 흡수. `IsMalformed=true`로 표시.
- **재귀 한계:** `ProtocolContext.Depth`가 16 초과 시 더 이상 체이닝하지 않고 "Data" 노드로 종료.
- **스레드 안전성:** Builder는 stateless. 동시 호출 가능. 단, 일반적으로 UI 스레드 또는 파싱 전용 스레드에서 호출.

---

### 3.4 IF-12 — DecoderRegistry

**파일:** `SharpShark.Application/Parsing/DecoderRegistry.cs`

```csharp
public sealed class DecoderRegistry
{
    public DecoderRegistry(IEnumerable<IProtocolDecoder> decoders);
    
    public IProtocolDecoder? FindDecoderFor(
        ReadOnlySpan<byte> data, ProtocolContext context);
    
    public IProtocolDecoder GetByName(string protocolName);
}
```

#### 책임

- DI에서 주입된 모든 `IProtocolDecoder`를 보관.
- 주어진 데이터와 컨텍스트에 매칭되는 디코더를 우선순위 순으로 검색.

#### 메서드 계약

**`FindDecoderFor`**
- **반환:** 매칭되는 디코더 중 `Priority`가 가장 높은 것. 없으면 null.
- **스레드 안전성:** 읽기 전용. 다중 스레드 안전.

**`GetByName`**
- **던지는 예외:** `KeyNotFoundException` — 해당 이름의 디코더가 없는 경우
- 디코더 이름 충돌은 등록 시점에 검증 (생성자에서 throw).

---

## 4. 예외 계층

본 프로젝트의 커스텀 예외는 다음과 같이 정의한다.

```csharp
namespace SharpShark.Domain.Exceptions;

public class SharpSharkException : Exception
{
    protected SharpSharkException(string message, Exception? inner = null)
        : base(message, inner) { }
}

public sealed class CaptureException : SharpSharkException
{
    public CaptureException(string message, Exception? inner = null)
        : base(message, inner) { }
}

public sealed class NpcapNotInstalledException : SharpSharkException
{
    public NpcapNotInstalledException()
        : base("Npcap driver is not installed. Please install Npcap from https://npcap.com.") { }
}

public sealed class DecoderConflictException : SharpSharkException
{
    public DecoderConflictException(string protocolName)
        : base($"Multiple decoders registered for protocol '{protocolName}'.") { }
}
```

### 예외 사용 원칙

| 상황 | 예외 |
|------|------|
| Npcap 부재 | `NpcapNotInstalledException` |
| 인터페이스 오픈 실패 | `CaptureException` |
| 잘못된 인자 | `ArgumentException` / `ArgumentNullException` |
| 잘못된 상태 전이 | `InvalidOperationException` |
| 손상된 패킷 | **예외 던지지 않음** — `ProtocolNode.IsMalformed=true` 사용 |

---

## 5. 스레드 안전성 매트릭스

| 컴포넌트 | 호출 가능 스레드 | 비고 |
|----------|------------------|------|
| `ICaptureService.Start/Stop` | UI 스레드 단일 호출자 | |
| `ICaptureService.PacketCaptured` raise | 캡처 스레드 | 핸들러는 빠르게 종료해야 함 |
| `INetworkInterfaceProvider.GetAvailableInterfaces` | 임의 | |
| `IProtocolDecoder.CanDecode/Decode` | 임의 | 순수 함수 |
| `CapturedPacket` 모든 멤버 | 임의 (불변) | |
| `ProtocolNode` 모든 멤버 | 임의 (불변) | |
| `CaptureSession.AppendBatch/Clear` | UI 스레드만 | |
| `PacketBatchQueue.TryEnqueue` | 임의 (캡처 스레드 호출 가정) | |
| `PacketBatchQueue.BatchReady` raise | Timer 스레드 | UI 갱신은 Dispatcher 경유 |
| `DecoderRegistry.FindDecoderFor` | 임의 | |

---

## 6. 명명 규약 (Naming Conventions)

| 종류 | 규칙 | 예시 |
|------|------|------|
| 인터페이스 | `I` + PascalCase | `ICaptureService` |
| 클래스/Record | PascalCase | `CapturedPacket` |
| 메서드 | PascalCase | `StartCapture` |
| 속성 | PascalCase | `IsCapturing` |
| 매개변수/지역변수 | camelCase | `interfaceName` |
| private 필드 | `_` + camelCase | `_packets` |
| 상수 | PascalCase | `DefaultBatchSize` |
| 이벤트 | PascalCase 동사 과거형 또는 -ing/-ed | `PacketCaptured`, `SessionStarted` |
| 비동기 메서드 | `Async` 접미사 | `LoadAsync` |
| Boolean | Is/Has/Can 접두 | `IsCapturing`, `HasError`, `CanDecode` |

---

## 7. 추적 매트릭스

| 인터페이스 | 관련 FR/NFR | 관련 유스케이스 |
|------------|-------------|----------------|
| `ICaptureService` | FR-010~013, NFR-020 | UC-02 |
| `INetworkInterfaceProvider` | FR-001 | UC-01 |
| `IProtocolDecoder` | FR-031, NFR-031 | UC-04 |
| `CapturedPacket` | FR-020 | UC-03 |
| `ProtocolNode` | FR-030, FR-032, NFR-021 | UC-04 |
| `CaptureSession` | FR-013, FR-041 | UC-02 |
| `CaptureOrchestrator` | FR-010~013 | UC-02 |
| `PacketBatchQueue` | NFR-001, NFR-002 | - |
| `ProtocolTreeBuilder` | FR-030, NFR-021 | UC-04 |
| `DecoderRegistry` | NFR-031 | UC-04 |

---

## 8. 변경 이력

| 버전 | 일자 | 변경 내용 | 작성자 |
|------|------|-----------|--------|
| v1.0 | 2026-05-15 | Phase 1 인터페이스 12종 명세 작성 | 대전싸피 |
