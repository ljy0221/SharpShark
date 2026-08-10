<#
.SYNOPSIS
    SharpShark 스모크 하네스 검증용 트래픽 생성기.

.DESCRIPTION
    디코더 6종(Ethernet / IPv4 / TCP / UDP / ICMP / ARP)을 모두 자극하는
    트래픽을 지정한 시간 동안 만들어낸다.

    스모크 하네스는 캡처하는 동안 블로킹하므로, 이 스크립트는 별도 창에서
    돌리거나 Start-Job 으로 백그라운드에 띄운 뒤 하네스를 실행한다.

.PARAMETER Seconds
    트래픽을 만들 시간(초). 스모크 하네스의 -s 보다 2~3초 길게 잡는다.

.PARAMETER Target
    ICMP 대상. 기본 8.8.8.8 (IPv4를 확실히 쓰려고 IP를 직접 지정한다)

.PARAMETER DnsServer
    DNS 질의를 보낼 서버. UDP/53 트래픽을 만든다.

.PARAMETER HttpUrl
    TCP 연결 대상.

.PARAMETER SkipArp
    ARP 캐시 삭제를 건너뛴다. 캐시 삭제에는 관리자 권한이 필요하다.

.EXAMPLE
    # 별도 창에서
    .\tools\generate-traffic.ps1 -Seconds 15

.EXAMPLE
    # 한 창에서 백그라운드 잡으로 띄우고 하네스 실행
    $job = Start-Job -FilePath .\tools\generate-traffic.ps1 -ArgumentList 15
    dotnet run --project tools/SharpShark.Smoke -- -i 3 -s 12
    Stop-Job $job; Remove-Job $job -Force

.NOTES
    docs/handbook/guides/06-smoke-harness.md 참고.
#>
[CmdletBinding()]
param(
    [int]$Seconds = 15,
    [string]$Target = '8.8.8.8',
    [string]$DnsServer = '8.8.8.8',
    [string]$HttpUrl = 'https://example.com',
    [switch]$SkipArp,
    [switch]$Quiet
)

$ErrorActionPreference = 'Continue'
$ProgressPreference = 'SilentlyContinue'   # Invoke-WebRequest 진행 막대가 출력을 어지럽힌다

function Write-Step {
    param([string]$Message)
    if (-not $Quiet) { Write-Host $Message }
}

# --- 기본 게이트웨이 찾기 (ARP 대상) ---
$gateway = $null
try {
    $route = Get-NetRoute -DestinationPrefix '0.0.0.0/0' -ErrorAction Stop |
             Sort-Object RouteMetric |
             Select-Object -First 1
    if ($route) { $gateway = $route.NextHop }
} catch {
    Write-Step "게이트웨이를 찾지 못했다. ARP 트래픽은 생성되지 않는다."
}

# --- ARP 캐시 비우기 ---
# 캐시가 살아 있으면 ARP 요청이 나가지 않는다.
if (-not $SkipArp) {
    $isAdmin = ([Security.Principal.WindowsPrincipal] `
                [Security.Principal.WindowsIdentity]::GetCurrent()
               ).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

    if ($isAdmin) {
        arp -d * 2>&1 | Out-Null
        Write-Step "ARP 캐시를 비웠다."
    } else {
        Write-Step "관리자 권한이 아니라 ARP 캐시를 비우지 못했다. ARP 패킷이 적게 잡힐 수 있다."
    }
}

Write-Step ""
Write-Step "트래픽 생성 $Seconds 초"
Write-Step "  ICMP  → $Target"
Write-Step "  UDP   → $DnsServer (DNS)"
Write-Step "  TCP   → $HttpUrl"
if ($gateway) { Write-Step "  ARP   → $gateway (게이트웨이)" }
Write-Step ""

$counts = @{ ICMP = 0; DNS = 0; TCP = 0; ARP = 0 }
$deadline = (Get-Date).AddSeconds($Seconds)
$round = 0

while ((Get-Date) -lt $deadline) {
    $round++

    # ICMP — 가장 확실하게 IPv4 패킷을 만든다
    ping -n 1 -w 1000 $Target | Out-Null
    if ($?) { $counts.ICMP++ }

    # UDP/53 — 캐시를 타지 않도록 매번 다른 이름을 묻는다
    try {
        Resolve-DnsName -Name "probe$round-$(Get-Random).example.com" `
                        -Server $DnsServer -QuickTimeout -ErrorAction Stop | Out-Null
        $counts.DNS++
    } catch {
        # NXDOMAIN 도 UDP 왕복은 일어났으므로 성공으로 친다
        $counts.DNS++
    }

    # TCP — 핸드셰이크 + TLS + 데이터
    try {
        Invoke-WebRequest -Uri $HttpUrl -UseBasicParsing -TimeoutSec 3 | Out-Null
        $counts.TCP++
    } catch {
        # 연결 실패해도 SYN 은 나갔다
        $counts.TCP++
    }

    # ARP — 캐시가 비어 있을 때만 실제 ARP 요청이 나간다
    if ($gateway) {
        ping -n 1 -w 500 $gateway | Out-Null
        if ($?) { $counts.ARP++ }
    }

    if (-not $Quiet) {
        $left = [Math]::Max(0, [int]($deadline - (Get-Date)).TotalSeconds)

        if ([Console]::IsOutputRedirected) {
            # Start-Job 이나 파일로 흘릴 때 `r 를 쓰면 전부 한 줄에 뭉개진다
            if ($round % 10 -eq 0) { Write-Host "  라운드 $round  남은 시간 ${left}초" }
        } else {
            Write-Host -NoNewline "`r  라운드 $round  남은 시간 ${left}초   "
        }
    }

    Start-Sleep -Milliseconds 150
}

Write-Step ""
Write-Step ""
Write-Step "완료 — ICMP $($counts.ICMP)  DNS $($counts.DNS)  TCP $($counts.TCP)  ARP $($counts.ARP) 라운드"
Write-Step "스모크 하네스 결과의 프로토콜 분포와 대조한다."
