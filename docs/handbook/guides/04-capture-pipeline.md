# 04. 캡처 파이프라인

> 패킷이 NIC에서 화면까지 오는 길, 그리고 그 사이의 스레드 경계.
> **관련 코드:** `src/SharpShark.Infra.Capture/`, `src/SharpShark.App/Capture/PacketBatchQueue.cs`, `src/SharpShark.Domain/Capture/` **관련 WBS:** 1.1.3

## 무엇을 푸는 문제인가

패킷은 **캡처 스레드**에서 도착한다. SharpPcap이 만든 스레드이고, 우리가 통제할 수 없다.
화면은 **UI 스레드**에서만 그릴 수 있다. WPF의 규칙이다.

1,000 pps(NFR-001)에서 패킷이 도착할 때마다 UI를 건드리면 두 가지가 깨진다.

- **UI 스레드가 마비된다.** `Dispatcher.Invoke`를 초당 1,000번 하면 렌더링할 짬이 없다.
- **캡처 스레드가 막힌다.** UI를 기다리는 동안 드라이버 버퍼가 넘쳐 패킷이 유실된다.

그래서 두 스레드 사이에 완충 장치를 둔다.

## 전체 흐름

```
 [캡처 스레드]                    [Timer 스레드]              [UI 스레드]

 NIC → Npcap
   │
   ▼
 SharpPcapCaptureService
   │  OnPacketArrival
   │  (일시정지 중이면 여기서 버림)
   ▼
 PacketCaptured 이벤트
   │
   ▼
 PacketBatchQueue.TryEnqueue ──►  ConcurrentQueue
   │                                   │
   │ false면 호출자가                   │ 100ms마다
   │ IncrementDropped                  ▼
   │                             BatchReady 이벤트
   │                                   │
   │                                   └── Dispatcher로 마샬링 ──► CaptureSession.AddBatch
   ▼                                                                      │
 (계속 다음 패킷)                                                          ▼
                                                                    패킷 목록 갱신
```

핵심은 **`BatchReady`가 UI 스레드가 아닌 Timer 스레드에서 발생한다**는 것이다. 구독자가 `Dispatcher.Invoke`로 넘길 책임을 진다. `PacketBatchQueue`는 WPF를 모른다 — App 계층은 UI에 의존하지 않기 때문이다 ([01. 솔루션 구조와 계층](01-solution-layout.md)).

## 상태 머신

```
Idle ──► Capturing ◄──► Paused
           │              │
           └──────┬───────┘
                  ▼
               Stopped   (종착점)
```

`Stopped`는 되돌아올 수 없다. FR-011이 "정지 후 동일 세션 재개는 지원하지 않는다"고 못박았기 때문이다. 새 캡처는 새 `CaptureSession`이다.

`CaptureSession`이 전이 규칙을 직접 지킨다. 잘못된 전이는 `InvalidOperationException`이다.

| 호출 | 막히는 경우 |
|------|-----------|
| `MarkCapturing()` | `Stopped`에서 재개 시도 |
| `MarkPaused()` | 캡처 중이 아닐 때 |
| `AddBatch()` | `Stopped` 세션에 추가 시도 |
| `Clear()` | 캡처 중일 때 (FR-013) |
| `MarkStopped()` | 없음 — 멱등 |

## 일시정지는 "수집을 멈추는 것"이다

SharpPcap에는 일시정지 개념이 없다. 선택지는 둘이었다.

1. **디바이스를 닫았다 다시 연다** — 재개 시 세션이 끊기고, 여는 데 시간이 걸린다
2. **디바이스는 열어둔 채 도착한 패킷을 버린다** ← 채택

`OnPacketArrival` 첫 줄에서 `_isPaused`면 즉시 `return`한다.

**대가:** 일시정지 중에 온 패킷은 **영영 사라진다.** "화면만 멈추고 수집은 계속"이 아니다. FR-012가 요구하는 것이 "패킷 수신을 멈추는 것"이므로 명세에는 맞지만, 사용자가 오해하기 쉬운 지점이다. UI에서 일시정지 표시를 낼 때 이 점을 드러내야 한다.

## 백프레셔 — 넘치면 버린다

큐가 `Capacity`(기본 10,000)에 도달하면 `TryEnqueue`가 `false`를 돌려주고 패킷을 버린다.

**막지 않고 버리는 이유:** 캡처 스레드를 블로킹하면 드라이버 버퍼가 넘쳐서 어차피 유실되고, 그때는 우리가 몇 개를 잃었는지조차 알 수 없다. 우리 손으로 버리면 최소한 셀 수는 있다.

`false`를 받은 호출자가 `CaptureSession.IncrementDropped()`를 부를 책임을 진다. 이 값은 상태 표시줄에 노출된다 (FR-041).

## 함정

**`ConcurrentQueue.Count`로 용량을 검사하면 안 된다.** `Count`는 그 순간의 스냅샷이라, 읽고 나서 `Enqueue`하는 사이에 다른 생산자가 끼어들어 용량을 넘길 수 있다. `Interlocked.Increment`로 **먼저 자리를 예약하고, 넘치면 되돌리는** 방식을 쓴다.

```csharp
if (Interlocked.Increment(ref _count) > Capacity)
{
    Interlocked.Decrement(ref _count);   // 예약 취소
    return false;
}
```

`여러_스레드가_동시에_넣어도_용량을_넘지_않는다` 테스트가 이걸 지킨다.

**Timer 콜백은 겹쳐서 들어온다.** `System.Threading.Timer`는 이전 콜백이 끝나기 전에 다음 tick을 던진다. 두 콜백이 같은 큐를 동시에 비우면 하나의 배치가 둘로 쪼개진다. `Lock.TryEnter()`로 한 번에 하나만 통과시키고, 놓친 tick은 그냥 건너뛴다 — 어차피 다음 tick이 온다.

**비우는 도중에도 생산자는 계속 넣는다.** `while (TryDequeue(...))`로 짜면 생산 속도가 소비 속도보다 빠를 때 루프가 끝나지 않는다. 진입 시점의 `Count`를 상한으로 잡고 그만큼만 가져간다.

**`_isPaused`는 `volatile`이어야 한다.** UI 스레드가 쓰고 캡처 스레드가 읽는다. 없으면 캡처 스레드가 낡은 값을 계속 볼 수 있다.

## 아직 안 된 것

- **`CaptureOrchestrator`가 없다.** `ICaptureService`의 이벤트를 받아 `PacketBatchQueue`에 넣고 세션 라이프사이클을 조율하는 조각(IF-09)이 아직 비어 있다. 지금은 캡처 서비스와 큐가 서로를 모른다. UI 작업(WBS 1.1.5)에서 연결한다.
- **`SharpPcapCaptureService`에 테스트가 없다.** 드라이버에 직접 붙어 있어 현재 구조로는 단위 테스트가 불가능하다. `CaptureDeviceList.Instance`를 추상화해 페이크를 끼울 수 있게 만들어야 한다.
- **`INetworkInterfaceProvider`가 문자열만 준다.** 설계(IF-07)의 `NetworkInterfaceInfo`(MAC/IP/상태 포함)가 아니라 `Description` 문자열 목록이다. 인터페이스 선택 UI를 만들 때 걸린다.
- **설계 문서와 이름이 다르다.** `07_interfaces.md`는 `AppendBatch`/`StartedAtUtc`를 쓰지만 코드는 `AddBatch`/`StartedAt`이다. 동작은 같다. 다음에 이 파일을 크게 손볼 때 한쪽으로 맞춘다.
- **`CapturedPacket.LinkLayer`와 `Summary`가 없다.** 설계(IF-04)에는 있으나 미구현. 패킷 목록 컬럼을 채울 때 필요해진다.
