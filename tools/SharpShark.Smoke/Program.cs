using System.Diagnostics;
using SharpShark.App.Capture;
using SharpShark.App.Parsing;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Capture;
using SharpShark.Infra.Capture;
using SharpShark.Infra.Parsing.Decoders;
using SharpShark.Smoke;

// 단위 테스트와 수동 UI 검증 사이의 구멍을 메우는 스모크 하네스.
// WPF 없이 인터페이스 조회 → 실제 캡처 → 디코딩 전 구간을 확인한다.
// 자세한 배경은 docs/handbook/guides/06-smoke-harness.md 참고.

var options = SmokeOptions.Parse(args);
if (options is null)
{
    SmokeOptions.PrintUsage();
    return ExitCodes.BadArguments;
}

if (options.HelpRequested)
{
    SmokeOptions.PrintUsage();
    return ExitCodes.Ok;
}

Console.OutputEncoding = System.Text.Encoding.UTF8;

// --- 조립 (App.xaml.cs의 DI 구성과 같은 그래프를 손으로 만든다) ---
var interfaceProvider = new SharpPcapInterfaceProvider();
using var captureService = new SharpPcapCaptureService();
var queue = new PacketBatchQueue(capacity: 100_000, flushInterval: TimeSpan.FromMilliseconds(100));
using var orchestrator = new CaptureOrchestrator(captureService, queue, interfaceProvider);

var registry = new DecoderRegistry([
    new EthernetDecoder(),
    new IPv4Decoder(),
    new ArpDecoder(),
    new TcpDecoder(),
    new UdpDecoder(),
    new IcmpDecoder(),
]);
var treeBuilder = new ProtocolTreeBuilder(registry);

// --- 1. 인터페이스 조회 ---
IReadOnlyList<string> interfaces;
try
{
    interfaces = orchestrator.GetInterfaces();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"""
        인터페이스 목록을 읽을 수 없다.

        Npcap이 설치되어 있는지 확인한다: https://npcap.com
        원인: {ex.GetType().Name}: {ex.Message}
        """);
    return ExitCodes.NoDriver;
}

if (interfaces.Count == 0)
{
    Console.Error.WriteLine("""
        인터페이스가 하나도 없다.

        Npcap이 설치되지 않았거나 드라이버 서비스가 내려가 있다.
          확인: Get-Service npcap
        """);
    return ExitCodes.NoInterfaces;
}

Console.WriteLine($"인터페이스 {interfaces.Count}개 발견");
for (var i = 0; i < interfaces.Count; i++)
    Console.WriteLine($"  [{i}] {interfaces[i]}");
Console.WriteLine();

if (options.ListOnly) return ExitCodes.Ok;

var target = options.ResolveInterface(interfaces);
if (target is null)
{
    Console.Error.WriteLine($"'{options.InterfaceSelector}' 와 맞는 인터페이스가 없다.");
    return ExitCodes.BadArguments;
}

if (options.InterfaceSelector is null)
    Console.WriteLine($"인터페이스를 지정하지 않아 자동으로 골랐다. 다르면 -i 로 지정한다.\n");

// --- 2. 캡처 ---
var stats = new CaptureStats();

orchestrator.BatchReady += (_, batch) =>
{
    foreach (var packet in batch)
    {
        var tree = treeBuilder.Build(packet);
        stats.Record(packet, tree, PacketSummarizer.Summarize(tree));
    }
};

Console.WriteLine($"캡처 시작: {target}");
Console.WriteLine($"기간: {options.Seconds}초  (Ctrl+C로 중단)");
Console.WriteLine();

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;          // 프로세스를 즉시 죽이지 않고 정상 종료 경로로 보낸다
    cancellation.Cancel();
};

var stopwatch = Stopwatch.StartNew();

try
{
    orchestrator.StartCapture(target);
}
catch (Exception ex)
{
    Console.Error.WriteLine($"""
        캡처를 시작할 수 없다: {target}

        관리자 권한으로 실행했는지 확인한다.
        인터페이스가 활성 상태(케이블 연결/Wi-Fi 접속)인지도 확인한다.
        원인: {ex.GetType().Name}: {ex.Message}
        """);
    return ExitCodes.CaptureFailed;
}

try
{
    var deadline = TimeSpan.FromSeconds(options.Seconds);
    var lastReportedSecond = -1;

    while (stopwatch.Elapsed < deadline && !cancellation.IsCancellationRequested)
    {
        await Task.Delay(250, CancellationToken.None);

        var line = $"  {stopwatch.Elapsed.TotalSeconds,5:F1}초 경과  수신 {stats.Total,7:N0}건";

        if (!Console.IsOutputRedirected)
        {
            // 터미널이면 같은 줄을 덮어쓴다
            Console.Write($"\r{line}");
            continue;
        }

        // 파일이나 파이프로 흘릴 때 \r 를 쓰면 전부 한 줄에 뭉개진다.
        // 초당 한 줄만 남긴다.
        var second = (int)stopwatch.Elapsed.TotalSeconds;
        if (second == lastReportedSecond) continue;

        lastReportedSecond = second;
        Console.WriteLine(line);
    }
}
finally
{
    orchestrator.StopCapture();
    stopwatch.Stop();
}

Console.WriteLine();
Console.WriteLine();

// --- 3. 결과 ---
var session = orchestrator.CurrentSession;
var dropped = session?.DroppedPacketCount ?? 0;

stats.Report(Console.Out, stopwatch.Elapsed, dropped, options.SampleCount);

return stats.Verdict(Console.Out, dropped);
