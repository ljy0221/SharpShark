namespace SharpShark.Smoke;

/// <summary>프로세스 종료 코드. CI나 스크립트에서 판정에 쓴다.</summary>
internal static class ExitCodes
{
    public const int Ok = 0;
    public const int BadArguments = 1;
    public const int NoDriver = 2;
    public const int NoInterfaces = 3;
    public const int CaptureFailed = 4;
    public const int NoPackets = 5;
    public const int TooManyMalformed = 6;
}

internal sealed record SmokeOptions(
    int Seconds,
    string? InterfaceSelector,
    int SampleCount,
    bool ListOnly,
    bool HelpRequested = false)
{
    /// <returns>파싱에 실패하면 null</returns>
    public static SmokeOptions? Parse(string[] args)
    {
        var seconds = 5;
        string? selector = null;
        var samples = 5;
        var listOnly = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--list" or "-l":
                    listOnly = true;
                    break;

                case "--seconds" or "-s":
                    if (!TryTakeInt(args, ref i, out seconds) || seconds <= 0) return null;
                    break;

                case "--interface" or "-i":
                    if (++i >= args.Length) return null;
                    selector = args[i];
                    break;

                case "--samples":
                    if (!TryTakeInt(args, ref i, out samples) || samples < 0) return null;
                    break;

                case "--help" or "-h":
                    return new SmokeOptions(seconds, selector, samples, listOnly, HelpRequested: true);

                default:
                    Console.Error.WriteLine($"알 수 없는 인자: {args[i]}");
                    return null;
            }
        }

        return new SmokeOptions(seconds, selector, samples, listOnly);
    }

    private static bool TryTakeInt(string[] args, ref int index, out int value)
    {
        value = 0;
        return ++index < args.Length && int.TryParse(args[index], out value);
    }

    /// <summary>
    /// 실제 트래픽이 흐르지 않는 의사(pseudo) 어댑터. 자동 선택에서만 제외한다.
    /// </summary>
    /// <remarks>
    /// 이름 문자열 매칭은 임시방편이다. INetworkInterfaceProvider가 설계(IF-07)대로
    /// NetworkInterfaceInfo(IsUp/IsLoopback 포함)를 주면 그 값으로 판단해야 한다.
    /// </remarks>
    private static readonly string[] PseudoAdapterMarkers =
    [
        "WAN Miniport",
        "loopback",
    ];

    /// <summary>
    /// 인터페이스를 고른다. 숫자면 인덱스, 문자열이면 부분 일치.
    /// 지정하지 않으면 의사 어댑터를 뺀 첫 번째를 쓴다.
    /// </summary>
    public string? ResolveInterface(IReadOnlyList<string> interfaces)
    {
        if (InterfaceSelector is null)
        {
            // [0]을 그냥 쓰면 WAN Miniport가 잡혀 "패킷 0건"으로 끝나기 쉽다
            return interfaces.FirstOrDefault(IsLikelyPhysical) ?? interfaces[0];
        }

        if (int.TryParse(InterfaceSelector, out var index))
            return index >= 0 && index < interfaces.Count ? interfaces[index] : null;

        return interfaces.FirstOrDefault(
            name => name.Contains(InterfaceSelector, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsLikelyPhysical(string description)
        => !PseudoAdapterMarkers.Any(
            marker => description.Contains(marker, StringComparison.OrdinalIgnoreCase));

    public static void PrintUsage() => Console.WriteLine("""
        SharpShark 스모크 하네스 — WPF 없이 캡처·디코딩 전 구간을 확인한다.

        사용법:
          dotnet run --project tools/SharpShark.Smoke -- [옵션]

        옵션:
          -l, --list              인터페이스만 나열하고 끝낸다 (관리자 권한 불필요)
          -s, --seconds <N>       캡처 시간. 기본 5초
          -i, --interface <값>    인터페이스 인덱스 또는 이름 일부. 기본 [0]
              --samples <N>       출력할 샘플 패킷 수. 기본 5
          -h, --help              이 도움말

        예:
          dotnet run --project tools/SharpShark.Smoke -- --list
          dotnet run --project tools/SharpShark.Smoke -- -i Wi-Fi -s 10

        캡처에는 Npcap 설치와 관리자 권한이 필요하다.

        종료 코드: 0 정상 / 1 인자 오류 / 2 드라이버 없음 / 3 인터페이스 없음
                   4 캡처 실패 / 5 패킷 0건 / 6 malformed 과다
        """);
}
