# 02. 빌드·테스트 환경

> 이 프로젝트를 클론한 사람이 처음 해야 할 일과, 테스트가 어떻게 구성돼 있는지.
> **관련 코드:** `tests/**`, `.editorconfig`, `.github/workflows/ci.yml`, `src/SharpShark.UI/app.manifest` **관련 WBS:** 1.1.2

## 무엇을 푸는 문제인가

패킷 캡처는 **관리자 권한 + Npcap 드라이버 + 실제 네트워크 트래픽**을 요구한다. 이 셋이 다 필요하면 테스트를 자동화할 수 없다.

그래서 계층을 나눌 때부터 이 셋에 의존하지 않는 코드를 따로 뒀다 ([01. 솔루션 구조와 계층](01-solution-layout.md)). 테스트는 그 부분만 검증한다.

## 처음 실행하기

```bash
dotnet build SharpShark.slnx     # .sln 아님 — .slnx다
dotnet test  SharpShark.slnx
```

빌드·테스트에는 **관리자 권한도 Npcap도 필요 없다.** 앱을 실제로 실행할 때만 필요하다.

앱 실행은 [Npcap](https://npcap.com/)을 설치한 뒤 **관리자 권한으로** 해야 한다. `app.manifest`가 `requireAdministrator`로 돼 있어 실행 시 UAC 승격을 요구한다.

## 테스트 구성

| 프로젝트 | 검증 대상 | 외부 의존 |
|---------|----------|----------|
| `tests/SharpShark.Domain.Tests` | `CaptureSession` 상태 전이, `DecoderRegistry` 조회 규칙 | 없음 |
| `tests/SharpShark.App.Tests` | `ProtocolTreeBuilder`의 디코더 체이닝 흐름 | 없음 (Stub 디코더 사용) |
| `tests/SharpShark.Infra.Parsing.Tests` | 각 프로토콜 디코더 | PacketDotNet (드라이버 불필요) |

프레임워크는 xUnit이다.

**테스트 메서드명은 한글로 쓴다.** 검증 내용을 문장으로 남기는 쪽이 실패 리포트를 읽기 쉽다.

```csharp
[Fact]
public void hint가_null이면_최상위_디코더를_반환한다()
```

`.editorconfig`에서 `tests/**`에 한해 명명 규칙 진단(IDE1006)을 끈 이유가 이것이다.

**Stub 디코더 패턴.** `DecoderRegistry`와 `ProtocolTreeBuilder`는 `IProtocolDecoder`만 알면 되므로, 테스트에서는 실제 디코더 대신 "지정한 hint에만 반응하는" 최소 구현을 주입한다. PacketDotNet 없이 체이닝 로직만 정확히 검증할 수 있다. 의존성 역전이 실제로 값을 하는 지점이다.

## 테스트가 잡아낸 것

`CaptureSession.Packets`는 원래 이랬다.

```csharp
private readonly List<CapturedPacket> _packets = [];
public IReadOnlyList<CapturedPacket> Packets => _packets;
```

반환 타입이 `IReadOnlyList<T>`라 읽기 전용처럼 보이지만, **런타임 객체는 여전히 `List<T>`다.** 호출부에서 `(List<CapturedPacket>)session.Packets`로 되캐스팅하면 세션 밖에서 패킷을 지우거나 끼워넣을 수 있다.

`ReadOnlyCollection<T>` 래퍼를 한 번 만들어 캐싱하는 방식으로 고쳤다. 래퍼는 원본 리스트를 들여다보므로 `AddBatch`/`Clear`의 변경이 그대로 비치고, 접근할 때마다 새로 할당하지 않는다.

> 교훈: **인터페이스 반환 타입은 캡슐화를 보장하지 않는다.** 컬렉션을 밖으로 내보낼 때는 실제 객체가 무엇인지 봐야 한다.

## CI

`.github/workflows/ci.yml` — `main` 브랜치 push와 PR에서 Release 빌드 + 테스트를 돌린다.

**러너는 `windows-latest`여야 한다.** `SharpShark.UI`가 `net10.0-windows`(WPF)를 타깃하므로 솔루션 전체 빌드는 Linux에서 되지 않는다.

러너에는 Npcap이 없다. 따라서 **실제 캡처를 요구하는 테스트는 작성하지 않는다.** 캡처 경로를 검증하려면 저장된 pcap 파일을 읽는 방식이어야 하는데, 그건 Phase 3의 파일 입출력이 생긴 뒤에나 가능하다.

## 함정

**`requireAdministrator`는 디버깅에도 걸린다.** Visual Studio나 `dotnet run`을 일반 권한으로 띄우면 앱이 시작되지 않는다. Visual Studio 자체를 관리자로 실행해야 한다. 캡처를 안 건드리는 UI 작업 중에도 마찬가지라 번거롭다 — 불편하면 `app.manifest`의 `level`을 임시로 `asInvoker`로 바꿔 작업하되, **커밋하지 않도록 주의한다.**

**`dotnet new xunit`의 기본 `UnitTest1.cs`는 지운다.** 빈 껍데기 테스트가 통과 개수만 부풀린다.

## 아직 안 된 것

- **`Infra.Parsing.Tests`가 비어 있다.** 디코더 테스트는 WBS 1.1.4.12 작업이다.
- **`ICaptureService` 구현 테스트가 없다.** `SharpPcapCaptureService`는 드라이버에 직접 붙어 있어 현재 구조로는 테스트할 수 없다. 캡처 원본을 추상화해 페이크를 끼울 수 있게 만들어야 한다.
- **커버리지 측정이 없다.** `08_test_plan.md`는 Domain 80% / App 70%를 목표로 하지만 측정 수단이 아직 없다.
