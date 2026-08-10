using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using SharpShark.App.Capture;
using SharpShark.App.Parsing;
using SharpShark.Domain.Abstractions;
using SharpShark.Infra.Capture;
using SharpShark.Infra.Parsing.Decoders;
using SharpShark.UI.ViewModels;

namespace SharpShark.UI;

/// <summary>
/// 애플리케이션 진입점이자 <b>유일한 조립 지점</b>(Composition Root).
/// 구체 타입을 아는 곳은 여기뿐이다 — 아래 계층은 생성자로 의존성을 받기만 한다.
/// </summary>
public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _services = BuildServices();

        var window = new MainWindow
        {
            DataContext = _services.GetRequiredService<MainViewModel>()
        };
        window.Show();
    }

    private ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();

        // --- Infrastructure ---
        services.AddSingleton<ICaptureService, SharpPcapCaptureService>();
        services.AddSingleton<INetworkInterfaceProvider, SharpPcapInterfaceProvider>();

        // --- 디코더 ---
        // 등록 순서가 곧 우선순위다. DecoderRegistry는 CanDecode가 참인 첫 번째를 고른다.
        // 디코더는 상태가 없으므로 싱글턴으로 둔다.
        services.AddSingleton<IProtocolDecoder, EthernetDecoder>();
        services.AddSingleton<IProtocolDecoder, IPv4Decoder>();
        services.AddSingleton<IProtocolDecoder, ArpDecoder>();
        services.AddSingleton<IProtocolDecoder, TcpDecoder>();
        services.AddSingleton<IProtocolDecoder, UdpDecoder>();
        services.AddSingleton<IProtocolDecoder, IcmpDecoder>();
        services.AddSingleton<DecoderRegistry>();

        // --- Application ---
        services.AddSingleton<ProtocolTreeBuilder>();

        // 용량과 배치 주기는 성능 튜닝 지점이므로 여기서 명시한다.
        // 생성자 기본값에 맡기면 어떤 값으로 도는지 조립부만 봐서는 알 수 없다.
        services.AddSingleton(_ => new PacketBatchQueue(
            capacity: 10_000,
            flushInterval: PacketBatchQueue.DefaultFlushInterval));

        services.AddSingleton<CaptureOrchestrator>();

        // --- Presentation ---
        services.AddSingleton(_ => Dispatcher);
        services.AddSingleton<MainViewModel>();

        return services.BuildServiceProvider();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 캡처 스레드와 Timer를 정리한 뒤 종료한다.
        // 이걸 빼먹으면 창을 닫아도 프로세스가 남는다.
        _services?.Dispose();
        base.OnExit(e);
    }
}
