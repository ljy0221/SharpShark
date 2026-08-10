# SharpShark

C#/WPF 기반 네트워크 패킷 분석기 (Wireshark 유사). **1인 학습 프로젝트**이므로 산출물의 목적은 동작하는 코드 + **후임 개발자가 읽고 이해할 수 있는 기록**이다.

## 빌드

```bash
dotnet build SharpShark.slnx     # 구형 .sln 아님 — .slnx다
dotnet test  SharpShark.slnx

# 실제 캡처·디코딩 확인 (Npcap 필요)
dotnet run --project tools/SharpShark.Smoke -- --list
dotnet run --project tools/SharpShark.Smoke -- -s 5
```

트래픽이 없으면 아무것도 검증되지 않는다. 캡처하는 동안 `tools/generate-traffic.ps1` 을 함께 돌린다 (디코더 6종을 모두 자극한다).

단위 테스트는 드라이버를 건드리지 않는다. **"테스트 통과"는 "패킷을 잡을 수 있다"를 뜻하지 않는다** — 캡처·파싱을 실제로 바꿨다면 스모크 하네스까지 돌린다 (`docs/handbook/guides/06-smoke-harness.md`).

## 구조

`src/` 아래 4계층. 참조는 전부 `Domain` 방향으로 흐르고 `Domain`은 아무것도 참조하지 않는다.

```
UI ──► App ──► Domain ◄── Infra.Capture / Infra.Parsing
```

- `SharpShark.Domain` — 모델 + 추상화. NuGet 의존성 없음, 순수 C#
- `SharpShark.App` — 유스케이스 조율 (⚠️ `Application` 아님 — WPF 충돌, `docs/handbook/adr/0001`)
- `SharpShark.Infra.Capture` — SharpPcap 래핑
- `SharpShark.Infra.Parsing` — PacketDotNet 래핑 + 디코더
- `SharpShark.UI` — WPF. DI 컨테이너는 여기에만 존재

자세한 내용: `docs/handbook/guides/01-solution-layout.md`

## 문서 규칙 (중요)

문서는 두 종류이고 역할이 다르다.

| 위치 | 역할 | 언제 건드리나 |
|------|------|-------------|
| `docs/phase1/` | 기획·SRS·설계. **무엇을 만들 것인가** | 계획 자체가 바뀔 때만 |
| `docs/handbook/` | 개발 핸드북. **어떻게 만들었고 왜 그랬나** | 코드를 바꿀 때마다 |

### `src/**`를 바꿀 때는 핸드북을 함께 갱신한다

이건 선택이 아니라 이 프로젝트의 기본 작업 절차다. **코드 변경과 같은 커밋**에 넣는다.

- 새 모듈/기능 → `docs/handbook/guides/NN-topic.md` 신규 또는 기존 가이드에 절 추가
- 동작 변경 → 해당 가이드 갱신. 추가만 하지 말고 **틀려진 서술을 지운다**
- 대안이 여럿인 선택 → `docs/handbook/adr/NNNN-title.md`
- 삽질/함정 → 해당 가이드의 "함정" 절
- 오타·서식·순수 리팩터링 → 문서 불필요

새 문서를 추가하면 `docs/handbook/README.md` 인덱스 표에 한 줄 추가한다.

작성 규칙 전문은 `docs/handbook/CONVENTIONS.md`. 핸드북을 쓸 때는 `/handbook` 스킬을 쓴다.

## 커밋

한글 conventional commits. 기존 이력의 스타일을 따른다.

```
feat: Infra.Parsing 디코더 및 Application 계층 구현
chore: NuGet 패키지 설치 (SharpPcap, PacketDotNet, DI)
refactor: SharpShark.Application → SharpShark.App 리네임
```

WBS 워크패키지 단위로 커밋한다. 커밋 전 `dotnet build`가 통과해야 한다.

## 작업 순서

`docs/phase1/04_wbs.md`의 WBS ID를 따른다. 현재 Phase 1 진행 중이며, 워크패키지 완료 시 WBS 문서가 아니라 **핸드북**에 결과를 기록한다.
