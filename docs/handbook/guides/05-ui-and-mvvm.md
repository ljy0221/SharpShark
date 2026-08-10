# 05. UI와 MVVM

> 화면이 어떻게 조립되고, 캡처된 패킷이 어떤 경로로 DataGrid에 닿는지.
> **관련 코드:** `src/SharpShark.UI/**`, `src/SharpShark.App/Capture/CaptureOrchestrator.cs` **관련 WBS:** 1.1.5, 1.1.6.1

## 무엇을 푸는 문제인가

WPF에서 화면을 만드는 방법은 두 가지다.

- **코드비하인드에 다 넣기** — 빠르지만 테스트가 불가능하고, 캡처 로직과 화면 로직이 엉킨다
- **MVVM** — 뷰모델이 상태와 판단을 갖고, XAML은 바인딩만 한다

이 프로젝트는 MVVM을 쓴다. 코드비하인드에 남는 것은 **뷰 없이는 뜻이 없는 동작**뿐이다 — 스크롤 위치, 모달 띄우기.

## 조립 (Composition Root)

구체 타입을 아는 곳은 `App.xaml.cs` **한 곳뿐**이다.

```
App.OnStartup
  └─ BuildServices()
       ├─ ICaptureService          → SharpPcapCaptureService
       ├─ INetworkInterfaceProvider→ SharpPcapInterfaceProvider
       ├─ IProtocolDecoder × 6     → Ethernet, IPv4, ARP, TCP, UDP, ICMP
       ├─ DecoderRegistry          → 위 6개를 IEnumerable로 주입받는다
       ├─ ProtocolTreeBuilder
       ├─ PacketBatchQueue         → capacity 10,000 / 100ms
       ├─ CaptureOrchestrator
       ├─ Dispatcher               → App의 UI 스레드 Dispatcher
       └─ MainViewModel
```

`App.xaml`에는 `StartupUri`가 없다. 창을 XAML이 자동으로 띄우면 DataContext를 넣을 자리가 없어서, `OnStartup`에서 직접 만들고 뷰모델을 꽂는다.

**디코더 등록 순서가 곧 우선순위다.** `DecoderRegistry`는 `CanDecode`가 참인 **첫 번째**를 고른다 ([03. 프로토콜 디코딩](03-protocol-decoding.md)).

## 패킷이 화면에 닿기까지

```
캡처 스레드 ──► PacketBatchQueue ──► Timer 스레드 ──────────► UI 스레드
                                        │                        │
                                  MainViewModel.OnBatchReady     │
                                        │                        │
                                  ① 트리 파싱                     │
                                  ② 요약 추출                     │
                                  ③ PacketRowViewModel 생성       │
                                        │                        │
                                  Dispatcher.BeginInvoke ───────► AppendRows
                                                                  │
                                                                  ObservableCollection에 추가
```

**파싱은 Timer 스레드에서 끝낸다.** UI 스레드에는 완성된 행만 넘긴다.
1,000 pps에서 파싱까지 UI 스레드가 하면 화면이 멈춘다 (NFR-002).

`Dispatcher.BeginInvoke`(비동기)를 쓴다. `Invoke`(동기)를 쓰면 Timer 스레드가 UI를 기다리게 되고, 그동안 큐가 쌓인다.

캡처 스레드와 Timer 스레드의 관계는 [04. 캡처 파이프라인](04-capture-pipeline.md) 참고.

## 핵심 타입

| 타입 | 위치 | 역할 |
|------|------|------|
| `MainViewModel` | `UI/ViewModels/` | 화면 전체의 상태와 명령 |
| `PacketRowViewModel` | `UI/ViewModels/` | DataGrid 한 줄. **불변** |
| `ProtocolNodeViewModel` | `UI/ViewModels/` | TreeView 노드 |
| `ViewModelBase` / `RelayCommand` | `UI/Common/Mvvm/` | INotifyPropertyChanged / ICommand 보일러플레이트 |
| `PacketSummarizer` | `App/Parsing/` | 트리에서 목록 컬럼 값을 뽑는다 |
| `CaptureOrchestrator` | `App/Capture/` | 캡처 서비스·큐·세션을 엮는다 |

### `PacketRowViewModel`이 불변이고 `INotifyPropertyChanged`를 구현하지 않는 이유

캡처된 패킷은 나중에 바뀌지 않는다. 그런데 수만 개가 만들어진다.
줄마다 이벤트 구독을 달면 메모리와 GC 압력이 그만큼 늘어난다. 바뀌지 않는 데이터에 변경 알림은 순수한 낭비다.

### `CaptureOrchestrator`가 왜 필요한가

없어도 UI가 캡처 서비스·큐·세션을 직접 붙일 수는 있다. 그러면 **"정지할 때 큐를 먼저 비우고 세션을 닫는다"** 같은 규칙이 UI 코드에 흩어진다. 그 규칙 하나만 틀려도 마지막 배치가 `"정지된 세션에는 추가 불가"` 예외를 맞는다.

조율자를 두면 그 규칙이 한 곳에 있고, WPF 없이 테스트할 수 있다 (`CaptureOrchestratorTests`).

## 화면 구성 (WF-01)

`MainWindow.xaml`은 `DockPanel` 하나에 위에서부터 쌓는다.

| 영역 | 컨트롤 | 비고 |
|------|--------|------|
| ① 메뉴 | `Menu` | File / Capture / View / Help |
| ② 툴바 | `ToolBarTray` | 인터페이스 ComboBox, Start/Stop/Pause/Clear, Auto-scroll |
| ⑤ 상태 표시줄 | `StatusBar` | State, Packets, Dropped, Elapsed, 메시지 (FR-041) |
| ③④ 본문 | `Grid` 2행 + `GridSplitter` | 패킷 목록 2 : 프로토콜 트리 3 |

`DockPanel`은 **마지막 자식이 남은 공간을 채운다**. 그래서 본문 `Grid`를 맨 끝에 둔다.

### 데이터 가상화는 선택이 아니다

패킷이 수만 건이면 `DataGrid`가 행을 전부 만들다 죽는다 (NFR-001/002). 세 가지가 다 켜져 있어야 한다.

```xml
EnableRowVirtualization="True"
VirtualizingPanel.VirtualizationMode="Recycling"
ScrollViewer.CanContentScroll="True"
```

`CanContentScroll="False"`면 픽셀 단위 스크롤이 되면서 **가상화가 조용히 꺼진다.** 켜놓고도 느리면 여기부터 본다.

## 함정

**`Application`을 그냥 쓸 수 없다.** `App.xaml.cs`는 `System.Windows.Application`으로 완전 한정해야 한다 — 자세한 사정은 [ADR-0001](../adr/0001-app-layer-namespace.md).

**Microsoft DI는 생성자 기본값을 받아주지만, 기대지 않는 편이 낫다.** `PacketBatchQueue(int capacity = 10_000, ...)`를 그냥 등록하면 어떤 값으로 도는지 조립부만 봐서는 알 수 없다. 팩토리로 명시했다.

**`RelayCommand`는 `CommandManager.RequerySuggested`에 붙어 있다.** WPF가 UI 이벤트 후마다 알아서 버튼 활성 상태를 다시 물어보지만, **UI 이벤트 없이 상태가 바뀌면 갱신되지 않는다.** 캡처 스레드에서 상태가 바뀌는 경우가 그렇다. `MainViewModel.State` setter가 `RelayCommand.RaiseCanExecuteChanged()`를 직접 부르는 이유다.

**뷰모델이 `MessageBox`를 부르면 안 된다.** 테스트가 불가능해지고 App 계층이 WPF에 묶인다. 대신 이벤트(`ErrorOccurred`)와 델리게이트(`ConfirmClear`)로 뷰에 위임한다. 뷰는 그걸 `MessageBox`로 구현하지만, 뷰모델은 그 사실을 모른다.

**`_viewModel.Dispose()`를 창 닫을 때 불러야 한다.** 캡처 스레드와 Timer가 살아 있으면 창을 닫아도 프로세스가 남는다. `App.OnExit`의 `_services.Dispose()`도 같은 이유다.

## 실측 검증 (2026-08-10)

앱을 띄워 UI Automation으로 확인한 결과다. 12항목 체크리스트 중 10개 통과.

| 확인 | 결과 | 근거 |
|------|------|------|
| 인터페이스 목록 (FR-001/002) | ✅ | ComboBox 5개 채워짐 |
| 캡처 시작 (FR-010) | ✅ | 610 → 1,226 → 4,400 → 6,648건 |
| 목록 컬럼 (FR-020) | ✅ | 실제 IP·포트·프로토콜 표시 |
| 자동 스크롤 (FR-022) | ✅ | OFF 시 5120행 고정, ON 시 6537행 추적 |
| 프로토콜 트리 (FR-030) | ✅ | Frame→Ethernet→IPv4→UDP 계층과 필드 |
| 일시정지·재개 (FR-012) | ✅ | 4,400에서 정지 → 재개 시 Capturing |
| 정지 (FR-011) | ✅ | 목록 유지, 버튼 상태 전환 |
| 캡처 중 Clear 비활성 (FR-013) | ✅ | `IsEnabled=False` |
| 상태 표시줄 (FR-041) | ✅ | State/Packets/Dropped/Elapsed 갱신 |
| 창 닫기 → 프로세스 종료 | ✅ | 잔존 프로세스 없음 |

**데이터 가상화가 실제로 동작한다.** 4,400행 중 **12행만 실체화**됐다. NFR-002의 직접 근거다.

### 검증을 어렵게 만드는 것들

**`requireAdministrator` 때문에 UI 자동화가 원천 봉쇄된다.** 앱이 상위 무결성으로 뜨면 일반 권한 프로세스에서 UI Automation·`SetForegroundWindow`·창 캡처가 전부 막힌다(UIPI). 이번 검증은 **`asInvoker` 매니페스트로 빌드한 임시 사본**을 리포지토리 밖에 만들어 진행했다. 앞으로도 UI를 자동 검증하려면 같은 방법을 써야 한다.

**TreeView 노드의 UIA `Name`은 `ToString()`으로 나온다.** `SharpShark.UI.ViewModels.ProtocolNodeViewModel`이 14번 찍혀 렌더링 버그로 오인했지만, 화면은 정상이었다. WPF `ItemAutomationPeer`의 기본 동작이다. **자동화 결과만 보고 판단하면 안 되고 화면을 확인해야 한다.**

## 아직 안 된 것

- **확인 대화상자(FR-013)와 단축키(FR-023)가 미검증이다.** Clear는 동작하지만 확인 대화상자를 관찰하지 못했고, 같은 방법으로 Help▸About의 `MessageBox`도 탐지되지 않아 "대화상자 없음"과 "탐지 실패"를 구분할 수 없었다. 단축키는 포그라운드 잠금으로 입력 주입이 실패했다. **둘 다 사람이 직접 눌러 확인해야 한다** (WBS 1.1.5.13).
- **전용 다이얼로그가 없다.** WF-02(인터페이스 선택), WF-03(Npcap 안내), WF-04(초기화 확인), WF-05(단축키)를 모두 `MessageBox`로 처리했다. 기능(FR-013 확인 대화상자, NFR-011 명확한 오류)은 충족하지만 와이어프레임의 모양은 아니다.
- **인터페이스 목록이 문자열이다.** 설계(IF-07)의 `NetworkInterfaceInfo`(MAC/IP/상태)가 아니라 `Description` 문자열이라, ComboBox에 상태 아이콘이나 IP를 못 보여준다.
- **뷰모델 단위 테스트가 없다.** `MainViewModel`이 `Dispatcher`를 직접 받아서 WPF 없이 테스트할 수 없다. 추상화하면 가능하다.
- **Elapsed가 일시정지를 반영하지 않는다.** 타이머만 멈추고 `StartedAt` 기준으로 계산하므로, 재개하면 일시정지 동안의 시간이 한꺼번에 반영된다.
- **테마·스타일이 기본값이다** (WBS 1.1.5.1의 Themes 부분).
