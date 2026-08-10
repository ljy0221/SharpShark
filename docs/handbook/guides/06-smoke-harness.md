# 06. 스모크 하네스

> 단위 테스트가 통과해도 앱이 동작한다는 보장은 없다. 그 사이를 메우는 도구.
> **관련 코드:** `tools/SharpShark.Smoke/**` **관련 WBS:** 1.1.3.7, 1.1.5.13

## 무엇을 푸는 문제인가

검증에는 세 층이 있는데, 가운데가 비어 있었다.

| 층 | 수단 | 검증되는 것 | 자동화 |
|----|------|-----------|--------|
| 1 | `dotnet test` | 디코더 로직, 큐 동시성, 상태 전이 | ✅ |
| 2 | **스모크 하네스** | **SharpPcap 실연동, 실제 트래픽 파싱** | 반자동 |
| 3 | UI 수동 체크리스트 | WPF 바인딩, 사용성 | ❌ |

1층은 전부 페이크와 손으로 만든 바이트로 돈다 ([02. 빌드·테스트 환경](02-build-and-test.md)). **실제 드라이버를 한 번도 건드리지 않는다.** 그래서 "테스트 84개 통과"가 "패킷을 잡을 수 있다"를 뜻하지 않는다.

3층은 사람이 창을 띄워야 하고, 문제가 생겼을 때 원인이 파싱인지 바인딩인지 구분되지 않는다.

2층이 그 사이를 메운다. **WPF 없이** 인터페이스 조회 → 실제 캡처 → 디코딩 → 요약 추출까지 전 구간을 돌린다.

## 쓰는 법

```bash
# 인터페이스만 확인
dotnet run --project tools/SharpShark.Smoke -- --list

# 자동 선택된 인터페이스로 5초 캡처
dotnet run --project tools/SharpShark.Smoke

# 인터페이스와 시간을 지정, 샘플 20건
dotnet run --project tools/SharpShark.Smoke -- -i 3 -s 10 --samples 20
```

출력은 프로토콜 분포, malformed 비율, 주소 미해석 건수, 샘플 패킷, 그리고 판정이다.

관리자 권한은 Npcap 설치 옵션에 달렸다. "Restrict Npcap driver's access to Administrators only"를 켜고 설치했다면 캡처에 승격이 필요하다. 끄고 설치했다면 일반 권한으로도 잡힌다.

### 트래픽이 없으면 아무것도 검증되지 않는다

한적한 네트워크에서 그냥 돌리면 ARP 브로드캐스트만 몇 건 잡히고 끝난다. 그래서 트래픽 생성기를 같이 둔다.

**`tools/generate-traffic.ps1`** — 디코더 6종을 모두 자극하는 트래픽을 만든다.

| 만드는 것 | 방법 |
|----------|------|
| ICMP | `ping 8.8.8.8` |
| UDP | `Resolve-DnsName` (매번 다른 이름을 물어 캐시를 피한다) |
| TCP | `Invoke-WebRequest https://example.com` |
| ARP | 게이트웨이 ping (관리자면 `arp -d *` 로 캐시를 먼저 비운다) |

하네스는 캡처하는 동안 블로킹하므로 **트래픽은 그 사이에 흘러야 한다.** 한 창에서 끝내려면 백그라운드 잡으로 띄운다.

```powershell
$job = Start-Job -FilePath .\tools\generate-traffic.ps1 -ArgumentList 15
Start-Sleep -Seconds 3        # 잡 프로세스가 뜰 시간을 준다
dotnet run --project tools/SharpShark.Smoke -- -s 12 --samples 10
Stop-Job $job; Remove-Job $job -Force
```

별도 창에서 돌려도 된다.

```powershell
.\tools\generate-traffic.ps1 -Seconds 20
```

생성기가 끝나며 찍는 라운드 수와 하네스의 프로토콜 분포를 대조하면 "내가 만든 트래픽이 실제로 잡혔는지"를 확인할 수 있다.

**부하 확인(NFR-001)에는 이 생성기로 부족하다.** 초당 수십 건 수준이다. 1,000 pps를 보려면 대용량 다운로드(`curl -o NUL <큰 파일 URL>`)나 LAN의 다른 머신과 `iperf3` 를 쓴다. 그때 `폐기` 가 0에서 벗어나는 지점이 실제 처리 한계다.

## 무엇을 보는가

숫자 세 개가 핵심이다.

**malformed 비율** — 5%를 넘으면 실패로 친다. 디코더가 실제 트래픽을 못 읽고 있다는 뜻이다. 손으로 만든 테스트 패킷은 통과하는데 실제 패킷이 깨진다면 대개 최소 길이 상수나 헤더 옵션 처리가 원인이다 ([03. 프로토콜 디코딩](03-protocol-decoding.md)).

**주소 미해석 건수** — `Source`/`Destination`이 `-`로 나온 패킷. 대부분 IPv6처럼 아직 디코더가 없는 프로토콜이다. 실패로 치지는 않고 참고로 알린다.

**폐기 건수** — 큐 백프레셔로 버려진 패킷. 0이 아니면 용량이나 배치 주기를 볼 때다 (NFR-001, [04. 캡처 파이프라인](04-capture-pipeline.md)).

## 종료 코드

스크립트나 CI에서 판정할 수 있게 코드를 나눴다.

| 코드 | 뜻 |
|------|-----|
| 0 | 정상 |
| 1 | 인자 오류 |
| 2 | 드라이버 없음 (`wpcap` 로드 실패) |
| 3 | 인터페이스 0개 |
| 4 | 캡처 시작 실패 (대개 권한) |
| 5 | 패킷 0건 |
| 6 | malformed 과다 |

2와 3을 나눈 이유: **드라이버가 없는 것**과 **드라이버는 있는데 쓸 NIC가 없는 것**은 대응이 다르다. 전자는 Npcap 설치, 후자는 어댑터 상태 확인이다.

## 조립을 손으로 한 이유

`Program.cs`는 `App.xaml.cs`의 DI 그래프를 DI 컨테이너 없이 손으로 만든다. 중복처럼 보이지만 의도한 것이다.

- 하네스가 UI 프로젝트를 참조하면 `net10.0-windows`에 묶여 Windows 밖에서 빌드조차 안 된다
- 조립을 **두 번 독립적으로 쓰면** 한쪽이 틀렸을 때 드러난다. 실제로 `PacketBatchQueue` 등록이 생성자 기본값에 의존하던 문제를 이쪽을 만들며 다시 확인했다

**주의:** 디코더를 추가하면 `App.xaml.cs`와 여기 **두 곳 모두** 등록해야 한다. 한쪽만 고치면 하네스는 통과하는데 앱에서는 안 잡히는(또는 그 반대) 상황이 된다.

## 함정

**`--list`는 관리자 권한이 없어도 되지만 캡처는 안 된다.** 디바이스 열거와 열기는 권한 요구가 다르다. `--list`가 잘 되는데 캡처가 4번 코드로 죽으면 권한 문제다.

**`Ctrl+C`를 눌러도 바로 죽지 않는다.** `e.Cancel = true`로 정상 종료 경로를 타게 해서, 큐에 남은 패킷을 흘려보내고 통계를 낸 뒤 끝낸다. 즉시 죽이면 마지막 배치가 통째로 사라진다.

**집계는 Timer 스레드에서 들어온다.** `CaptureStats`의 모든 갱신이 락 안에 있는 이유다. `BatchReady`는 UI 스레드가 아니다.

**`.ps1` 은 BOM 없이 저장하면 Windows PowerShell 5.1에서 깨진다.** `generate-traffic.ps1` 을 처음 만들었을 때 이 함정을 밟았다.

```
Start-Job : Missing closing ')' in expression.
+ ... TCP $($counts.TCP)  ARP $($counts.ARP) ?쇱슫??
```

PowerShell 5.1은 BOM 없는 `.ps1` 을 **UTF-8이 아니라 시스템 ANSI 코드페이지로 읽는다.** 한글 주석과 문자열이 깨지면서 괄호 균형이 무너져 파싱 자체가 실패한다. 파일에는 반드시 UTF-8 BOM을 붙여둔다.

```powershell
# BOM 확인 — 239,187,191 이어야 한다
[System.IO.File]::ReadAllBytes('tools\generate-traffic.ps1')[0..2]

# 편집기가 BOM을 떼어냈다면 다시 붙인다
$p = (Resolve-Path .\tools\generate-traffic.ps1).Path
$t = [System.IO.File]::ReadAllText($p, [System.Text.UTF8Encoding]::new($false))
[System.IO.File]::WriteAllText($p, $t, [System.Text.UTF8Encoding]::new($true))
```

더 나쁜 점은 **이 실패가 조용하다는 것**이다. 잡이 파싱 오류로 죽어도 하네스는 주변 트래픽을 잡아 "정상" 판정을 낸다. 생성기 출력을 반드시 같이 확인해야 하는 이유다.

**`\r` 진행 표시는 리다이렉트되면 뭉개진다.** 하네스와 생성기 모두 `Console.IsOutputRedirected` / `[Console]::IsOutputRedirected` 를 보고, 터미널이면 같은 줄을 덮어쓰고 파이프면 줄 단위로 남긴다.

**인터페이스 자동 선택은 임시방편이다.** `--list` 의 `[0]` 은 보통 `WAN Miniport` 같은 의사 어댑터라 아무것도 잡히지 않는다. 그래서 `-i` 를 생략하면 이름에 `WAN Miniport`/`loopback` 이 없는 첫 항목을 고른다.

이 규칙은 `SharpShark.App/Capture/InterfaceSelector.cs` 에 있고 **UI와 하네스가 같은 것을 쓴다.** 처음에는 하네스에만 넣었다가, UI 검증 중 앱도 똑같이 `WAN Miniport` 를 기본 선택한다는 것을 발견해 App 계층으로 옮겼다.

문자열 매칭이라 취약하다 — `INetworkInterfaceProvider` 가 설계(IF-07)대로 `NetworkInterfaceInfo(IsUp/IsLoopback)` 를 주면 그걸로 판단해야 한다.

## 실측 결과 (2026-08-10)

Npcap 설치 후 트래픽 생성기와 함께 돌린 결과다. **마일스톤 M3(캡처 모듈 동작)과 M4(파싱 모듈 동작)의 근거**가 된다.

```
수신        555건  (68 pps)
폐기        0건

프로토콜 분포
  TCP            208  (37.5%)
  ARP            118  (21.3%)
  UDP            111  (20.0%)
  ICMP           110  (19.8%)
  Ethernet         6  (1.1%)
  IPv4             2  (0.4%)

malformed   0건  (0.0%)
주소 미해석  0건  (0.0%)

판정: 정상 — 캡처와 디코딩이 동작한다.
```

**디코더 6종이 모두 실트래픽에서 동작한다.** 손으로 만든 테스트 패킷이 아니라 실제 NIC를 지나간 바이트다.

읽는 법:

- **`Ethernet` 1.1%** — 체인이 Ethernet에서 끊긴 프레임. EtherType이 IPv6(0x86DD)이거나 STP/LLDP 같이 디코더가 없는 것들이다. 정상이다.
- **`IPv4` 0.4%** — IPv4까지는 갔는데 Protocol이 TCP/UDP/ICMP가 아닌 것 (IGMP 등).
- **`주소 미해석 0건`** — 요약 추출이 모든 패킷에서 주소를 뽑아냈다. Ethernet만 있는 프레임도 MAC으로 채워진다.

드라이버 없음 경로도 Npcap 설치 전에 확인했다.

```
$ dotnet run --project tools/SharpShark.Smoke -- --list
인터페이스 목록을 읽을 수 없다.
원인: DllNotFoundException: Unable to load DLL 'wpcap' ...
$ echo $?   → 2
```

**아직 검증되지 않은 것:** WPF UI. 이 하네스는 App 계층까지만 돌린다. 화면 바인딩·자동 스크롤·트리 표시는 사람이 창을 띄워 확인해야 한다 (WBS 1.1.5.13, M5).

## 아직 안 된 것

- **CI에서 돌지 않는다.** GitHub Actions 러너에는 Npcap이 없다. 러너에 드라이버를 설치하는 것은 가능하지만 그럴 가치가 있는지는 아직 판단하지 않았다.
- **pcap 파일 입력이 없다.** Phase 3에서 pcap 리더가 생기면 저장된 파일로 돌릴 수 있고, 그러면 CI에서도 실행 가능해진다. 지금 구조에서 가장 값진 후속 작업이다.
- **성능 측정이 pps뿐이다.** NFR-001의 1,000 pps 검증(WBS 1.1.6.3)에는 메모리와 CPU 추이도 필요하다.
