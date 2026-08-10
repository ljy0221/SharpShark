using SharpShark.Domain.Capture;
using SharpShark.Domain.Protocols;

namespace SharpShark.Smoke;

/// <summary>
/// 캡처 결과를 집계한다.
/// BatchReady는 Timer 스레드에서 오므로 모든 갱신을 락으로 감싼다.
/// </summary>
internal sealed class CaptureStats
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, int> _byProtocol = [];
    private readonly List<string> _samples = [];
    private readonly List<string> _malformedSamples = [];

    private int _total;
    private int _malformed;
    private int _unresolvedAddresses;
    private long _totalBytes;

    /// <summary>malformed 비율이 이 값을 넘으면 파싱 문제로 본다.</summary>
    private const double MalformedFailureRatio = 0.05;

    public int Total => Volatile.Read(ref _total);

    public void Record(CapturedPacket packet, IReadOnlyList<ProtocolNode> tree, PacketSummary summary)
    {
        lock (_gate)
        {
            _total++;
            _totalBytes += packet.Length;

            var protocol = summary.ProtocolName;
            _byProtocol[protocol] = _byProtocol.GetValueOrDefault(protocol) + 1;

            if (tree.Any(n => n.IsMalformed))
            {
                _malformed++;
                if (_malformedSamples.Count < 3)
                    _malformedSamples.Add($"#{packet.Number} len={packet.Length} {Hex(packet.RawData)}");
            }

            // 주소를 못 뽑았다는 건 요약 로직이나 디코더에 구멍이 있다는 뜻이다
            if (summary.Source == "-" || summary.Destination == "-")
                _unresolvedAddresses++;

            if (_samples.Count < 32)
                _samples.Add(
                    $"#{packet.Number,-6} {packet.RelativeTime.TotalSeconds,9:F6}  " +
                    $"{Truncate(summary.Source, 21),-21} → {Truncate(summary.Destination, 21),-21} " +
                    $"{protocol,-8} {packet.Length,5}  {Truncate(summary.Info, 44)}");
        }
    }

    public void Report(TextWriter output, TimeSpan elapsed, int dropped, int sampleCount)
    {
        lock (_gate)
        {
            var pps = elapsed.TotalSeconds > 0 ? _total / elapsed.TotalSeconds : 0;

            output.WriteLine("── 결과 ──────────────────────────────────────────────");
            output.WriteLine($"  기간        {elapsed.TotalSeconds:F1}초");
            output.WriteLine($"  수신        {_total:N0}건  ({pps:N0} pps)");
            output.WriteLine($"  폐기        {dropped:N0}건  (큐 백프레셔)");
            output.WriteLine($"  총 바이트    {_totalBytes:N0}");
            output.WriteLine();

            if (_total == 0) return;

            output.WriteLine("  프로토콜 분포");
            foreach (var (protocol, count) in _byProtocol.OrderByDescending(p => p.Value))
                output.WriteLine($"    {protocol,-10} {count,7:N0}  ({(double)count / _total:P1})");
            output.WriteLine();

            output.WriteLine($"  malformed   {_malformed:N0}건  ({(double)_malformed / _total:P1})");
            output.WriteLine($"  주소 미해석  {_unresolvedAddresses:N0}건  ({(double)_unresolvedAddresses / _total:P1})");
            output.WriteLine();

            if (sampleCount > 0 && _samples.Count > 0)
            {
                output.WriteLine($"  샘플 (앞 {Math.Min(sampleCount, _samples.Count)}건)");
                foreach (var sample in _samples.Take(sampleCount))
                    output.WriteLine($"    {sample}");
                output.WriteLine();
            }

            if (_malformedSamples.Count > 0)
            {
                output.WriteLine("  malformed 샘플 (앞부분 바이트)");
                foreach (var sample in _malformedSamples)
                    output.WriteLine($"    {sample}");
                output.WriteLine();
            }
        }
    }

    /// <summary>사람이 읽을 판정과 종료 코드를 낸다.</summary>
    public int Verdict(TextWriter output, int dropped)
    {
        lock (_gate)
        {
            if (_total == 0)
            {
                output.WriteLine("""
                    판정: 실패 — 패킷을 한 건도 받지 못했다.

                    확인할 것
                      - 관리자 권한으로 실행했는가
                      - 고른 인터페이스가 실제로 트래픽이 흐르는 것인가 (--list 로 확인)
                      - 캡처 중에 웹 브라우징 등으로 트래픽을 만들었는가
                    """);
                return ExitCodes.NoPackets;
            }

            var malformedRatio = (double)_malformed / _total;
            if (malformedRatio > MalformedFailureRatio)
            {
                output.WriteLine($"""
                    판정: 실패 — malformed 비율이 {malformedRatio:P1}로 너무 높다 (기준 {MalformedFailureRatio:P0}).

                    디코더가 실제 트래픽을 제대로 못 읽고 있다는 뜻이다.
                    위 malformed 샘플의 바이트를 03-protocol-decoding.md 의
                    최소 길이 상수와 대조해본다.
                    """);
                return ExitCodes.TooManyMalformed;
            }

            output.WriteLine("판정: 정상 — 캡처와 디코딩이 동작한다.");

            if (dropped > 0)
                output.WriteLine(
                    $"  참고: {dropped:N0}건이 폐기됐다. 큐 용량이나 배치 주기를 조정할 여지가 있다 (NFR-001).");

            if (_unresolvedAddresses > 0)
                output.WriteLine(
                    $"  참고: {_unresolvedAddresses:N0}건은 주소를 못 뽑았다. " +
                    "IPv6 등 아직 디코더가 없는 프로토콜일 가능성이 높다.");

            return ExitCodes.Ok;
        }
    }

    private static string Hex(byte[] data)
        => Convert.ToHexString(data.AsSpan(0, Math.Min(16, data.Length)));

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : string.Concat(value.AsSpan(0, max - 1), "…");
}
