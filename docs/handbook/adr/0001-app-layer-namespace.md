# 0001. Application 계층 네임스페이스를 `SharpShark.App`으로

- **상태:** 채택
- **일자:** 2026-08-10

## 맥락

설계 문서(`docs/phase1/06_architecture.md`)는 4계층 중 유스케이스 계층을 `SharpShark.Application`으로 명명했고, 그대로 프로젝트를 만들었다.

UI 프로젝트가 이 계층을 참조하는 순간 빌드가 깨졌다.

```
src/SharpShark.UI/App.xaml.cs(10,32): error CS0118:
'Application'은(는) 네임스페이스이지만 형식처럼 사용됩니다.
```

원인은 C#의 이름 해석 순서다. `App.xaml.cs`는 `namespace SharpShark.UI` 안에 있고, 여기서 한정되지 않은 이름 `Application`을 찾을 때 컴파일러는 바깥 네임스페이스 `SharpShark`부터 뒤진다. `SharpShark.Application`이 거기 있으므로 `using System.Windows;`로 들어온 `System.Windows.Application`보다 **먼저** 잡힌다.

WPF에서 `Application`은 피하기 어려운 타입이다 — `App : Application`, `Application.Current`, `Application.Current.Dispatcher`. UI 코드를 짤수록 계속 재발한다.

## 결정

Application 계층의 프로젝트·네임스페이스를 `SharpShark.App`으로 바꾼다.
설계 문서(06/07/08)의 계층명도 함께 갱신해 문서와 코드를 일치시킨다.

문서상의 계층 **이름**은 여전히 "Application Layer"다. 바뀐 것은 어셈블리/네임스페이스 식별자뿐이다.

## 고려한 대안

**1. `App.xaml.cs`에서 `System.Windows.Application`으로 완전 한정**

한 줄이면 끝난다. 하지만 고친 건 증상 하나뿐이다. 이후 `Application.Current`를 쓰는 모든 UI 파일에서 같은 오류가 다시 난다. 후임이 원인을 매번 다시 알아내야 한다.

**2. UI 프로젝트에 전역 using 별칭**

```xml
<Using Include="System.Windows.Application" Alias="Application" />
```

UI 프로젝트 전체에 한 번에 걸리고 설계 문서를 안 건드려도 된다. 실질적으로 유효한 해법이지만, csproj에 숨은 별칭이 있어서 "왜 이게 되지?"가 생긴다. 충돌을 없애는 게 아니라 가리는 쪽이다.

**3. `SharpShark.Core`로 리네임**

충돌은 확실히 사라진다. 하지만 이미 `SharpShark.Domain`이 있어서 "어느 쪽이 핵심인가"가 헷갈린다. Clean Architecture 문맥에서 Core는 보통 Domain을 가리킨다.

**4. `SharpShark.Services`로 리네임**

유스케이스 계층임이 이름에 드러나 가장 서술적이다. 다만 설계 문서 전반의 "Application Layer" 용어와 어긋나 문서-코드 대응이 흐려진다.

→ **`App`은 "Application"의 축약이라 설계 문서의 의도를 그대로 유지하면서 충돌만 제거한다.** 문서 수정량도 가장 적다.

## 결과

**좋아진 것**

- UI 프로젝트에서 `Application`을 아무 데서나 그냥 쓸 수 있다. 별칭도, 완전 한정도 필요 없다.
- 빌드 복구 (오류 0).

**감수하는 것**

- `SharpShark.UI` 안에 `App` 클래스(WPF)와 `SharpShark.App` 네임스페이스가 공존한다. 이름이 겹쳐 보이지만 충돌하지 않는다 — 안쪽 스코프의 `SharpShark.UI.App` 클래스가 먼저 잡히기 때문이다. 헷갈릴 소지는 남는다.
- 설계 문서와 실제 프로젝트명이 한 번 어긋났다가 맞춰졌다. 앞으로도 이런 일이 생기면 **코드를 문서에 맞추지 말고 문서를 갱신**한다.

**교훈**

루트 네임스페이스 아래 계층 이름을 정할 때는 **사용할 프레임워크의 최상위 타입명과 겹치는지** 먼저 확인한다. `Application`, `Window`, `Binding`, `Task`, `Path` 등이 상습범이다.
