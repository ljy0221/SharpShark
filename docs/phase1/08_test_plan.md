# 테스트 계획서 (Test Plan)

**프로젝트명:** SharpShark — C#/WPF 기반 네트워크 패킷 분석기

**문서 버전:** v1.0
**작성일:** 2026-05-15
**작성자:** 대전싸피
**문서 상태:** Draft
**관련 문서:** 02_srs.md, 06_architecture.md, 07_interfaces.md

---

## 1. 개요

### 1.1 목적

본 문서는 SharpShark Phase 1의 테스트 전략, 테스트 케이스, 커버리지 목표를 정의한다. 구현 단계에서 이 계획을 기준으로 테스트를 작성하고, 완료 기준(M6 베타)의 통과 여부를 판단한다.

### 1.2 테스트 범위

- **포함:** Phase 1에서 구현하는 모든 기능 요구사항(FR-001 ~ FR-041), 핵심 비기능 요구사항(NFR-001, 002, 020, 021, 030)
- **제외:** Phase 2 이후 기능, UI 자동화 테스트 (WPF는 UI 자동화 비용이 높으므로 수동 테스트로 대체), 보안 테스트

### 1.3 도구

| 도구 | 역할 | 라이선스 |
|------|------|----------|
| xUnit | 테스트 프레임워크 | Apache 2.0 |
| Shouldly | 어서션 | BSD-2 |
| Moq | Mock 객체 생성 | BSD-3 |
| Visual Studio 커버리지 | 코드 커버리지 측정 | VS Community 내장 (무료) |
| Visual Studio 진단 도구 | 성능/메모리 프로파일링 | VS Community 내장 (무료) |
| PerfView | 상세 GC/메모리 추적 | MIT |

---

## 2. 테스트 전략

### 2.1 테스트 피라미드

```
        ┌───────────┐
        │  수동 E2E  │  약 10%
        │  (WF 체크) │
       ─┴───────────┴─
      ┌───────────────┐
      │  통합 테스트   │  약 20%
      │ (모듈 간 연동) │
     ─┴───────────────┴─
    ┌─────────────────────┐
    │     단위 테스트      │  약 70%
    │ (클래스/메서드 단위)  │
    └─────────────────────┘
```

### 2.2 계층별 테스트 범위

#### 단위 테스트 (Unit Tests)

- **대상:** Domain 모델, Infra.Parsing 디코더, Application 서비스
- **원칙:**
  - 외부 의존성(Npcap, 파일시스템)은 모두 Mock으로 대체
  - 각 테스트는 독립적이고 순서에 무관
  - 테스트 메서드명: `대상_시나리오_기대결과` 패턴
    - 예: `CaptureSession_AppendBatch_WhenStopped_ThrowsInvalidOperationException`
- **프로젝트:** `SharpShark.Domain.Tests`, `SharpShark.Application.Tests`, `SharpShark.Infra.Parsing.Tests`

#### 통합 테스트 (Integration Tests)

- **대상:** `CaptureOrchestrator` ↔ `PacketBatchQueue` 연동, 디코더 체인 전체 흐름
- **원칙:**
  - Npcap 실제 드라이버가 없어도 동작하도록 pcap 파일 기반 픽스처 사용
  - 실제 raw bytes를 파싱하는 end-to-end 파이프라인 검증
- **프로젝트:** `SharpShark.IntegrationTests`

#### 수동 테스트 (Manual Tests)

- **대상:** WPF UI 동작, 실제 NIC 캡처, 장시간 안정성
- **방법:** 본 문서의 수동 테스트 체크리스트(7절) 순서대로 진행
- **기록:** 체크리스트 결과를 docs/test-results/phase1-manual.md에 기록

### 2.3 커버리지 목표 (NFR-030)

| 모듈 | 목표 커버리지 | 비고 |
|------|--------------|------|
| `SharpShark.Domain` | 80% 이상 | 핵심 모델, 순수 로직 |
| `SharpShark.Application` | 70% 이상 | 오케스트레이션 로직 |
| `SharpShark.Infra.Parsing` | 75% 이상 | 디코더별 검증 |
| `SharpShark.Infra.Capture` | 40% 이상 | Npcap 의존으로 Mock 한계 존재 |
| `SharpShark.UI` | 제외 | WPF ViewModel 일부만 단위 테스트 |
| **전체 평균** | **60% 이상** | NFR-030 요구사항 |

### 2.4 테스트 픽스처 전략

디코더 테스트를 위해 실제 네트워크 패킷의 raw bytes를 픽스처로 사용한다.

```
tests/
  SharpShark.Infra.Parsing.Tests/
    Fixtures/
      ethernet_arp.bin          (ARP 패킷)
      ethernet_ipv4_tcp_syn.bin (TCP SYN 패킷)
      ethernet_ipv4_udp.bin     (UDP 패킷)
      ethernet_ipv4_icmp.bin    (ICMP Echo)
      malformed_truncated.bin   (잘린 손상 패킷)
```

픽스처 파일은 Wireshark로 캡처하거나 직접 바이트 배열로 하드코딩한다.

---

## 3. 단위 테스트 케이스 — Domain

### 3.1 TC-001 ~ TC-002: 인터페이스 관리 (FR-001, 002)

#### TC-001 [FR-001] INetworkInterfaceProvider — 인터페이스 목록 반환

| 항목 | 내용 |
|------|------|
| **테스트 ID** | TC-001 |
| **관련 요구사항** | FR-001 |
| **테스트 유형** | 단위 |
| **테스트 대상** | `INetworkInterfaceProvider` 구현체 |

```csharp
// TC-001-1: 정상 반환
[Fact]
public void GetAvailableInterfaces_WhenNpcapInstalled_ReturnsNonNullList()
{
    var provider = new SharpPcapInterfaceProvider();
    var result = provider.GetAvailableInterfaces();
    result.ShouldNotBeNull();
}

// TC-001-2: Npcap 미설치 시 예외
[Fact]
public void GetAvailableInterfaces_WhenNpcapMissing_ThrowsNpcapNotInstalledException()
{
    var provider = new FakeUnavailableInterfaceProvider(); // Moq
    Should.Throw<NpcapNotInstalledException>(() => provider.GetAvailableInterfaces());
}

// TC-001-3: 반환된 각 항목은 Name이 비어있지 않음
[Fact]
public void GetAvailableInterfaces_EachItem_HasNonEmptyName()
{
    var mockProvider = new Mock<INetworkInterfaceProvider>();
    mockProvider.Setup(p => p.GetAvailableInterfaces()).Returns(
        new List<NetworkInterfaceInfo> {
            new() { Name = "Wi-Fi", Description = "Test", IsUp = true }
        });
    var result = mockProvider.Object.GetAvailableInterfaces();
    result.ShouldAllBe(i => !string.IsNullOrEmpty(i.Name));
}
```

#### TC-002 [FR-002] 인터페이스 선택 상태 반영

| 항목 | 내용 |
|------|------|
| **테스트 ID** | TC-002 |
| **관련 요구사항** | FR-002 |
| **테스트 유형** | 단위 |
| **테스트 대상** | `CaptureOrchestrator` |

```csharp
// TC-002-1: 선택된 인터페이스명이 캡처 서비스에 전달됨
[Fact]
public void StartCapture_WithInterfaceName_PassesNameToCaptureService()
{
    var mockService = new Mock<ICaptureService>();
    var sut = new CaptureOrchestrator(mockService.Object, ...);
    sut.StartCapture("Wi-Fi");
    mockService.Verify(s => s.Start("Wi-Fi"), Times.Once);
}
```

### 3.2 TC-010 ~ TC-013: 패킷 캡처 제어 (FR-010 ~ 013)

#### TC-010 [FR-010] 캡처 시작

```csharp
// TC-010-1: Start 호출 시 IsCapturing = true
[Fact]
public void StartCapture_WhenIdle_SetsIsCapturingTrue()
{
    var mockService = new Mock<ICaptureService>();
    mockService.SetupProperty(s => s.IsCapturing, false);
    var sut = new CaptureOrchestrator(mockService.Object, ...);
    sut.StartCapture("Wi-Fi");
    mockService.Object.IsCapturing.ShouldBeTrue();
}

// TC-010-2: 이미 캡처 중 재시작 시 예외
[Fact]
public void StartCapture_WhenAlreadyCapturing_ThrowsInvalidOperationException()
{
    var sut = BuildCapturingOrchestrator();
    Should.Throw<InvalidOperationException>(() => sut.StartCapture("Wi-Fi"));
}

// TC-010-3: 인터페이스명 null 시 예외
[Fact]
public void StartCapture_WhenInterfaceNameNull_ThrowsArgumentException()
{
    var sut = BuildIdleOrchestrator();
    Should.Throw<ArgumentException>(() => sut.StartCapture(null!));
}
```

#### TC-011 [FR-011] 캡처 정지

```csharp
// TC-011-1: Stop 후 IsCapturing = false
[Fact]
public void StopCapture_WhenCapturing_SetsIsCapturingFalse()
{
    var sut = BuildCapturingOrchestrator();
    sut.StopCapture();
    sut.CurrentSession!.State.ShouldBe(CaptureState.Stopped);
}

// TC-011-2: Stop 후 패킷은 메모리에 유지
[Fact]
public void StopCapture_PacketsAreRetained_InSession()
{
    var sut = BuildCapturingOrchestratorWithPackets(count: 5);
    sut.StopCapture();
    sut.CurrentSession!.Packets.Count.ShouldBe(5);
}

// TC-011-3: Stop은 멱등 호출 가능 (중복 호출 예외 없음)
[Fact]
public void StopCapture_CalledTwice_DoesNotThrow()
{
    var sut = BuildCapturingOrchestrator();
    sut.StopCapture();
    Should.NotThrow(() => sut.StopCapture());
}
```

#### TC-012 [FR-012] 일시정지 / 재개 (P1)

```csharp
// TC-012-1: 일시정지 시 State = Paused
[Fact]
public void PauseCapture_WhenCapturing_StateIsPaused() { ... }

// TC-012-2: 재개 시 State = Capturing
[Fact]
public void ResumeCapture_WhenPaused_StateIsCapturing() { ... }
```

#### TC-013 [FR-013] 세션 초기화

```csharp
// TC-013-1: Clear 후 패킷 목록 비어있음
[Fact]
public void ClearSession_AfterStop_PacketsAreEmpty()
{
    var sut = BuildStoppedOrchestratorWithPackets(count: 10);
    sut.ClearSession();
    sut.CurrentSession!.Packets.Count.ShouldBe(0);
}

// TC-013-2: 캡처 중 Clear 시 예외
[Fact]
public void ClearSession_WhenCapturing_ThrowsInvalidOperationException()
{
    var sut = BuildCapturingOrchestrator();
    Should.Throw<InvalidOperationException>(() => sut.ClearSession());
}
```

---

## 4. 단위 테스트 케이스 — Infra.Parsing (디코더)

### 4.1 TC-020 ~ TC-022: 패킷 목록 (FR-020 ~ 022)

#### TC-020 [FR-020] 패킷 목록 배치 추가

```csharp
// TC-020-1: 배치 추가 후 세션의 패킷 수 증가
[Fact]
public void AppendBatch_AddsPackets_ToSession()
{
    var session = new CaptureSession("test");
    var batch = BuildFakePackets(count: 3);
    session.AppendBatch(batch);
    session.TotalPacketCount.ShouldBe(3);
}

// TC-020-2: Number가 1부터 단조 증가
[Fact]
public void AppendBatch_PacketNumbers_AreSequential()
{
    var session = new CaptureSession("test");
    session.AppendBatch(BuildFakePackets(3));
    session.Packets.Select(p => p.Number).ShouldBe(new[] { 1, 2, 3 });
}
```

#### TC-021 [FR-021] 패킷 선택 → 트리 트리거 (통합)

→ 5절 통합 테스트에서 다룸

#### TC-022 [FR-022] 자동 스크롤 토글

→ 수동 UI 테스트 (TC-S 계열)에서 다룸

### 4.2 TC-023 [FR-023] 키보드 단축키

→ 수동 UI 테스트에서 다룸

### 4.3 TC-030 ~ TC-032: 프로토콜 파싱 (FR-030 ~ 032)

#### TC-030 [FR-030] 프로토콜 트리 최상위 노드 항상 반환

```csharp
// TC-030-1: 어떤 패킷이든 ProtocolTreeBuilder는 null을 반환하지 않음
[Fact]
public void Build_AnyPacket_ReturnsNonNullFrameNode()
{
    var builder = BuildProtocolTreeBuilder();
    var packet = BuildFakePacket(new byte[] { 0x00 }); // 최소 1바이트
    var result = builder.Build(packet);
    result.ShouldNotBeNull();
    result.Name.ShouldBe("Frame");
}
```

#### TC-031 [FR-031] 프로토콜별 디코더 단위 테스트

각 디코더에 대해 실제 raw bytes 픽스처를 사용한다.

**EthernetDecoder**

```csharp
// TC-031-1: Ethernet 헤더 정상 파싱
[Fact]
public void EthernetDecoder_ValidFrame_ParsesDestAndSrcMac()
{
    var decoder = new EthernetDecoder();
    var raw = File.ReadAllBytes("Fixtures/ethernet_ipv4_tcp_syn.bin");
    var ctx = new ProtocolContext { LinkLayer = LinkLayerType.Ethernet };
    decoder.CanDecode(raw, ctx).ShouldBeTrue();
    var node = decoder.Decode(raw, ctx);
    node.Name.ShouldBe("Ethernet II");
    node.Fields.ShouldContain(f => f.Name == "Destination");
    node.Fields.ShouldContain(f => f.Name == "Source");
    node.Fields.ShouldContain(f => f.Name == "Type");
    node.IsMalformed.ShouldBeFalse();
}
```

**IPv4Decoder**

```csharp
// TC-031-2: IPv4 필수 필드 파싱
[Fact]
public void IPv4Decoder_ValidPacket_ParsesRequiredFields()
{
    var decoder = new IPv4Decoder();
    var raw = LoadIpv4Payload("Fixtures/ethernet_ipv4_tcp_syn.bin");
    var ctx = new ProtocolContext { NextProtocolHint = 0x0800 };
    var node = decoder.Decode(raw, ctx);
    node.Fields.ShouldContain(f => f.Name == "Version");
    node.Fields.ShouldContain(f => f.Name == "TTL");
    node.Fields.ShouldContain(f => f.Name == "Protocol");
    node.Fields.ShouldContain(f => f.Name == "Source");
    node.Fields.ShouldContain(f => f.Name == "Destination");
}
```

**TcpDecoder**

```csharp
// TC-031-3: TCP SYN 플래그 파싱
[Fact]
public void TcpDecoder_SynPacket_ParsesFlagsCorrectly()
{
    var decoder = new TcpDecoder();
    var raw = LoadTcpPayload("Fixtures/ethernet_ipv4_tcp_syn.bin");
    var ctx = new ProtocolContext { NextProtocolHint = 6 };
    var node = decoder.Decode(raw, ctx);
    node.Fields.ShouldContain(f => f.Name == "Flags" && f.Value.Contains("SYN"));
}

// TC-031-4: UDP 디코더
[Fact]
public void UdpDecoder_ValidPacket_ParsesPortsAndLength() { ... }

// TC-031-5: ICMP Echo Request
[Fact]
public void IcmpDecoder_EchoRequest_ParsesTypeAndCode() { ... }

// TC-031-6: ARP Request
[Fact]
public void ArpDecoder_Request_ParsesOpcodeAndAddresses() { ... }
```

**CanDecode 계약 검증**

```csharp
// TC-031-7: CanDecode는 예외를 던지지 않음 (어떤 입력이라도)
[Theory]
[InlineData(new byte[] {})]
[InlineData(new byte[] { 0xFF })]
public void AllDecoders_CanDecode_NeverThrows(byte[] data)
{
    var decoders = new IProtocolDecoder[]
    {
        new EthernetDecoder(), new IPv4Decoder(),
        new TcpDecoder(), new UdpDecoder(),
        new IcmpDecoder(), new ArpDecoder()
    };
    var ctx = new ProtocolContext();
    foreach (var decoder in decoders)
        Should.NotThrow(() => decoder.CanDecode(data, ctx));
}
```

#### TC-032 [FR-032] 파싱 불가 페이로드 → Data 노드

```csharp
// TC-032-1: 식별 불가 페이로드는 "Data" 노드로 표시
[Fact]
public void Build_UnknownPayload_ReturnsDataNode()
{
    var builder = BuildProtocolTreeBuilder();
    var raw = BuildRawEthernetWithUnknownEtherType();
    var result = builder.Build(BuildFakePacket(raw));
    var dataNode = FindNodeRecursive(result, "Data");
    dataNode.ShouldNotBeNull();
}
```

### 4.4 TC-040 ~ TC-041: UI 레이아웃 (FR-040, 041)

→ 수동 UI 테스트에서 다룸

---

## 5. 통합 테스트 케이스

### 5.1 TC-INT-001: 디코더 체인 전체 흐름

```csharp
// TC-INT-001: TCP SYN raw bytes → Frame → Ethernet → IPv4 → TCP 트리 생성
[Fact]
public void ProtocolTreeBuilder_TcpSyn_ProducesFullChain()
{
    var registry = BuildRealDecoderRegistry(); // 실제 디코더 모두 등록
    var builder = new ProtocolTreeBuilder(registry);
    var raw = File.ReadAllBytes("Fixtures/ethernet_ipv4_tcp_syn.bin");
    var packet = BuildFakePacket(raw);
    
    var tree = builder.Build(packet);
    
    tree.Name.ShouldBe("Frame");
    var eth = tree.Children.FirstOrDefault(n => n.Name.StartsWith("Ethernet"));
    eth.ShouldNotBeNull();
    var ip = eth!.Children.FirstOrDefault(n => n.Name.StartsWith("Internet Protocol"));
    ip.ShouldNotBeNull();
    var tcp = ip!.Children.FirstOrDefault(n => n.Name.StartsWith("Transmission Control"));
    tcp.ShouldNotBeNull();
    tree.IsMalformed.ShouldBeFalse();
}
```

### 5.2 TC-INT-002: 손상된 패킷 처리 (NFR-021)

```csharp
// TC-INT-002: 잘린 패킷도 예외 없이 IsMalformed=true 반환
[Fact]
public void ProtocolTreeBuilder_MalformedPacket_ReturnsMalformedNode_NoException()
{
    var builder = BuildRealProtocolTreeBuilder();
    var truncated = File.ReadAllBytes("Fixtures/malformed_truncated.bin");
    var packet = BuildFakePacket(truncated);
    
    ProtocolNode result = null!;
    Should.NotThrow(() => result = builder.Build(packet));
    
    result.ShouldNotBeNull();
    // 손상된 경우 어딘가의 노드에 IsMalformed=true가 있어야 함
    var hasMalformed = FindMalformedRecursive(result);
    hasMalformed.ShouldBeTrue();
}
```

### 5.3 TC-INT-003: PacketBatchQueue 배치 발행

```csharp
// TC-INT-003: enqueue된 패킷이 100ms 이내에 BatchReady로 발행됨
[Fact]
public async Task PacketBatchQueue_AfterEnqueue_RaisesBatchReadyWithinInterval()
{
    var queue = new PacketBatchQueue(capacity: 1000,
                                    flushInterval: TimeSpan.FromMilliseconds(150));
    var received = new List<CapturedPacket>();
    queue.BatchReady += (_, batch) => received.AddRange(batch);
    queue.Start();
    
    queue.TryEnqueue(BuildFakePacket());
    queue.TryEnqueue(BuildFakePacket());
    
    await Task.Delay(300); // 2배 여유
    
    received.Count.ShouldBe(2);
    queue.Stop();
}

// TC-INT-004: 큐 용량 초과 시 TryEnqueue가 false 반환
[Fact]
public void PacketBatchQueue_OverCapacity_TryEnqueueReturnsFalse()
{
    var queue = new PacketBatchQueue(capacity: 2);
    queue.TryEnqueue(BuildFakePacket()).ShouldBeTrue();
    queue.TryEnqueue(BuildFakePacket()).ShouldBeTrue();
    queue.TryEnqueue(BuildFakePacket()).ShouldBeFalse(); // 용량 초과
}
```

---

## 6. 성능 테스트 케이스

### 6.1 TC-P01: 1,000 pps 처리율 (NFR-001)

**방법:** pcap 픽스처 파일에서 패킷을 1ms 간격으로 빠르게 주입하여 처리율 측정.

```csharp
// TC-P01: 1,000 pps 주입 시 드롭률 측정
[Fact]
public async Task PacketBatchQueue_At1000pps_DropRateUnder5Percent()
{
    const int totalPackets = 3000;
    const int pps = 1000;
    var queue = new PacketBatchQueue(capacity: 10_000);
    int dropped = 0;
    queue.Start();
    
    var sw = Stopwatch.StartNew();
    for (int i = 0; i < totalPackets; i++)
    {
        if (!queue.TryEnqueue(BuildFakePacket()))
            Interlocked.Increment(ref dropped);
        await Task.Delay(1); // 1ms = 1,000 pps
    }
    sw.Stop();
    
    double dropRate = (double)dropped / totalPackets * 100;
    dropRate.ShouldBeLessThan(5.0, $"Drop rate {dropRate:F1}% exceeded 5%");
    queue.Stop();
}
```

### 6.2 TC-P02: UI 응답성 (NFR-002)

**방법:** 캡처 중 사용자 입력 시뮬레이션 및 Dispatcher 응답 시간 측정.

- **측정 지표:** 패킷 100개/초 유입 중 `Dispatcher.Invoke` 완료까지 걸리는 시간
- **목표:** 100ms 이하
- **수행 환경:** Visual Studio 진단 도구 타임라인 뷰 사용
- **판정:** 자동화 불가. 수동 관찰 + 스크린샷으로 기록.

### 6.3 TC-P03: 메모리 사용량 (NFR-001)

```csharp
// TC-P03: 100,000 패킷 보관 시 메모리 1GB 이하
[Fact]
public void CaptureSession_With100kPackets_MemoryUnder1GB()
{
    GC.Collect();
    GC.WaitForPendingFinalizers();
    var before = GC.GetTotalMemory(true);
    
    var session = new CaptureSession("test");
    var batch = Enumerable.Range(0, 100_000)
        .Select(i => BuildFakePacketWithSize(averageBytes: 500))
        .ToList();
    session.AppendBatch(batch);
    
    GC.Collect();
    var after = GC.GetTotalMemory(true);
    var usedMb = (after - before) / 1024.0 / 1024.0;
    
    usedMb.ShouldBeLessThan(1024, $"Memory usage {usedMb:F0}MB exceeded 1GB");
}
```

### 6.4 TC-S01: 장시간 캡처 안정성 (NFR-020)

- **방법:** 실제 NIC에서 1시간 캡처 진행
- **판정 기준:**
  - 애플리케이션이 비정상 종료되지 않음
  - 메모리가 지속 증가하지 않음 (10분 단위로 메모리 스냅샷 비교)
  - 마지막 패킷이 처음 패킷과 동일한 품질로 표시됨
- **도구:** Visual Studio 진단 도구 - 메모리 사용량 그래프 + PerfView GC 로그
- **수행:** M6(베타) 단계에서 1회 수행, 결과를 docs/test-results/에 기록

### 6.5 TC-S02: 예외 처리 (NFR-021)

```csharp
// TC-S02: 캡처 중 손상된 패킷이 들어와도 캡처 계속됨
[Fact]
public void CaptureOrchestrator_MalformedPacket_CaptureDoesNotStop()
{
    var sut = BuildCapturingOrchestrator();
    // 손상된 패킷 주입
    FirePacketArrivedWith(sut, malformedBytes: new byte[] { 0xFF });
    // 그 다음 정상 패킷 주입
    FirePacketArrivedWith(sut, normalBytes: LoadTcpFixture());
    
    // 캡처 상태 유지 확인
    sut.CurrentSession!.State.ShouldBe(CaptureState.Capturing);
    // 손상 패킷도 세션에 포함됨
    sut.CurrentSession.TotalPacketCount.ShouldBe(2);
}
```

---

## 7. 수동 테스트 체크리스트

Phase 1 M5(알파) 및 M6(베타) 완료 판정 기준. 직접 실행하며 결과를 기록한다.

### 7.1 UC-01: 인터페이스 선택

| 번호 | 항목 | 기대 결과 | 결과 |
|------|------|-----------|------|
| MT-01 | 앱 실행 시 인터페이스 목록 표시 | NIC 목록이 표시됨 | □ |
| MT-02 | 인터페이스 새로고침 버튼 클릭 | 목록 재조회됨 | □ |
| MT-03 | NIC 하나 선택 후 Start 버튼 활성화 확인 | 버튼 활성화됨 | □ |
| MT-04 | Npcap 없는 환경에서 실행 (VM 등) | 오류 안내 + Npcap 링크 표시 | □ |

### 7.2 UC-02: 패킷 캡처 제어

| 번호 | 항목 | 기대 결과 | 결과 |
|------|------|-----------|------|
| MT-05 | Start 클릭 → 패킷 유입 시작 | 패킷 목록에 실시간 추가됨 | □ |
| MT-06 | Start 중 Start 버튼 비활성화 확인 | 버튼 비활성화됨 | □ |
| MT-07 | Stop 클릭 → 캡처 중단 | 새 패킷 추가 멈춤 | □ |
| MT-08 | Stop 후 패킷 목록 유지 확인 | 기존 패킷 그대로 남아있음 | □ |
| MT-09 | Stop 후 Clear → 확인 다이얼로그 표시 | WF-04 표시됨 | □ |
| MT-10 | Clear 후 목록 비어있음 | 패킷 목록 초기화됨 | □ |
| MT-11 | Ctrl+E로 캡처 시작/정지 토글 (FR-023) | 키보드로 제어 가능 | □ |

### 7.3 UC-03: 패킷 목록 탐색

| 번호 | 항목 | 기대 결과 | 결과 |
|------|------|-----------|------|
| MT-12 | 캡처 중 자동 스크롤 동작 | 최신 패킷으로 자동 이동 | □ |
| MT-13 | 스크롤 위로 올리면 자동 스크롤 중단 | 자동 스크롤 멈춤 | □ |
| MT-14 | ↑/↓ 키로 패킷 선택 이동 (FR-023) | 키보드 탐색 동작 | □ |
| MT-15 | Home/End 키로 처음/마지막 이동 (FR-023) | 처음/마지막 패킷으로 이동 | □ |
| MT-16 | 10,000 패킷 이상 시 UI 응답성 | 스크롤, 클릭 즉각 반응 | □ |
| MT-17 | No./Time/Source/Destination/Protocol/Length/Info 컬럼 표시 | 7개 컬럼 모두 표시 | □ |

### 7.4 UC-04: 패킷 상세 분석

| 번호 | 항목 | 기대 결과 | 결과 |
|------|------|-----------|------|
| MT-18 | TCP 패킷 클릭 → 트리에 Ethernet/IP/TCP 노드 표시 | 3계층 트리 표시 | □ |
| MT-19 | 각 트리 노드 펼치기/접기 | 토글 동작 | □ |
| MT-20 | ARP 패킷 → ARP 노드 표시 | ARP 계층 표시 | □ |
| MT-21 | UDP 패킷 → UDP 노드 표시 | UDP 계층 표시 | □ |
| MT-22 | ICMP 패킷 → ICMP 노드 표시 | ICMP 계층 표시 | □ |
| MT-23 | 손상된 패킷 → "Malformed Packet" 표시 | 트리 상단에 경고 표시 | □ |
| MT-24 | 다른 패킷 클릭 시 트리 갱신 | 이전 트리 지우고 새 트리 표시 | □ |

### 7.5 UI 레이아웃 및 사용성

| 번호 | 항목 | 기대 결과 | 결과 |
|------|------|-----------|------|
| MT-25 | GridSplitter 드래그로 패킷 목록/트리 크기 조정 | 크기 조정 동작 | □ |
| MT-26 | 상태 표시줄: 패킷 수, 경과 시간, 인터페이스명 표시 | 정보 정확하게 표시 | □ |
| MT-27 | 1280×800 해상도에서 전체 레이아웃 정상 표시 | 잘림 없이 표시 | □ |
| MT-28 | F1 키로 단축키 도움말 표시 (FR-023) | WF-05 표시됨 | □ |

### 7.6 안정성

| 번호 | 항목 | 기대 결과 | 결과 |
|------|------|-----------|------|
| MT-29 | 1시간 연속 캡처 후 비정상 종료 없음 (TC-S01) | 앱 정상 동작 | □ |
| MT-30 | 1시간 후 메모리 사용량 초기 대비 과도한 증가 없음 | 선형 증가 이하 | □ |

---

## 8. SRS 요구사항 추적 매트릭스 (최종 갱신)

| 요구사항 ID | 유형 | 우선순위 | Phase | 관련 UC | 테스트 케이스 | 테스트 유형 |
|-------------|------|----------|-------|---------|---------------|-------------|
| FR-001 | 기능 | P0 | 1 | UC-01 | TC-001 | 단위 |
| FR-002 | 기능 | P0 | 1 | UC-01 | TC-002 | 단위 |
| FR-010 | 기능 | P0 | 1 | UC-02 | TC-010 | 단위 |
| FR-011 | 기능 | P0 | 1 | UC-02 | TC-011 | 단위 |
| FR-012 | 기능 | P1 | 1 | UC-02 | TC-012 | 단위 |
| FR-013 | 기능 | P0 | 1 | UC-02 | TC-013 | 단위 |
| FR-020 | 기능 | P0 | 1 | UC-03 | TC-020 | 단위 |
| FR-021 | 기능 | P0 | 1 | UC-03 | TC-INT-001 | 통합 |
| FR-022 | 기능 | P1 | 1 | UC-03 | MT-12~13 | 수동 |
| FR-023 | 기능 | P1 | 1 | UC-03 | MT-11,14,15,28 | 수동 |
| FR-030 | 기능 | P0 | 1 | UC-04 | TC-030 | 단위 |
| FR-031 | 기능 | P0 | 1 | UC-04 | TC-031-1~6 | 단위 |
| FR-032 | 기능 | P1 | 1 | UC-04 | TC-032 | 단위 |
| FR-040 | 기능 | P0 | 1 | - | MT-25, MT-27 | 수동 |
| FR-041 | 기능 | P0 | 1 | - | MT-26 | 수동 |
| NFR-001 | 성능 | P0 | 1 | - | TC-P01, TC-P03 | 자동/단위 |
| NFR-002 | 성능 | P0 | 1 | - | TC-P02 | 수동+진단 |
| NFR-010 | 사용성 | P1 | 1 | - | MT-28 | 수동 |
| NFR-011 | 사용성 | P1 | 1 | - | MT-04 | 수동 |
| NFR-020 | 안정성 | P0 | 1 | - | TC-S01, MT-29,30 | 수동+진단 |
| NFR-021 | 안정성 | P0 | 1 | - | TC-INT-002, TC-S02 | 통합/단위 |
| NFR-030 | 유지보수 | P1 | 1 | - | 커버리지 측정 | 자동 |
| NFR-031 | 유지보수 | P1 | 1 | - | TC-031-7 | 단위 |
| NFR-032 | 유지보수 | P1 | 1 | - | MT-29 (로그 확인) | 수동 |
| CR-001 | 제약 | P0 | 1 | - | MT-04 (권한 오류 확인) | 수동 |
| CR-002 | 제약 | P0 | 1 | - | MT-04 | 수동 |
| CR-005 | 제약 | P0 | 전체 | - | 빌드 환경 검증 | 수동 |

---

## 9. 완료 기준 (Definition of Done)

### 9.1 테스트 완료 기준 (M6 베타 진입 조건)

- [ ] 단위 테스트 전체 통과 (실패 0건)
- [ ] 통합 테스트 전체 통과 (실패 0건)
- [ ] 전체 코드 커버리지 60% 이상 (NFR-030)
- [ ] 수동 테스트 체크리스트 MT-01 ~ MT-28 전체 통과
- [ ] TC-P01 (1,000 pps 드롭률 5% 이하) 통과
- [ ] TC-P03 (100,000 패킷 1GB 이하) 통과

### 9.2 릴리스 완료 기준 (M7 v0.1.0 진입 조건)

- [ ] 위 M6 기준 모두 충족
- [ ] TC-S01 (1시간 연속 캡처 안정성) 통과
- [ ] TC-P02 (UI 응답성 수동 검증) 통과
- [ ] 알려진 P0 버그 0건
- [ ] README 및 빌드 가이드 작성 완료

---

## 10. 변경 이력

| 버전 | 일자 | 변경 내용 | 작성자 |
|------|------|-----------|--------|
| v1.0 | 2026-05-15 | Phase 1 테스트 계획 작성. SRS 추적 매트릭스 최종 완성. | 대전싸피 |
