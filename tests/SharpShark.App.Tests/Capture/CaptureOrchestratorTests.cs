using SharpShark.App.Capture;
using SharpShark.Domain.Abstractions;
using SharpShark.Domain.Capture;

namespace SharpShark.App.Tests.Capture;

public class CaptureOrchestratorTests
{
    /// <summary>드라이버 없이 캡처 서비스를 흉내 낸다.</summary>
    private sealed class FakeCaptureService : ICaptureService
    {
        public event EventHandler<CapturedPacket>? PacketCaptured;

        public bool IsCapturing { get; private set; }
        public bool IsPaused { get; private set; }
        public string? StartedInterface { get; private set; }

        /// <summary>Start 호출 시 던질 예외. 디바이스를 못 여는 상황을 재현한다.</summary>
        public Exception? StartThrows { get; set; }

        public void Start(string interfaceName)
        {
            if (StartThrows is not null) throw StartThrows;

            StartedInterface = interfaceName;
            IsCapturing = true;
            IsPaused = false;
        }

        public void Pause() => IsPaused = true;
        public void Resume() => IsPaused = false;

        public void Stop()
        {
            IsCapturing = false;
            IsPaused = false;
        }

        /// <summary>패킷이 도착한 척한다.</summary>
        public void Emit(int number) => PacketCaptured?.Invoke(this, new CapturedPacket
        {
            Number = number,
            CapturedAt = DateTime.UtcNow,
            RawData = [0x00]
        });
    }

    private sealed class FakeInterfaceProvider(params string[] names) : INetworkInterfaceProvider
    {
        public IReadOnlyList<string> GetAvailableInterfaces() => names;
    }

    private static (CaptureOrchestrator Orchestrator, FakeCaptureService Service, PacketBatchQueue Queue)
        Build(int capacity = 100)
    {
        var service = new FakeCaptureService();
        // Timer가 끼어들지 않도록 주기를 길게 두고 FlushNow만 쓴다
        var queue = new PacketBatchQueue(capacity, TimeSpan.FromMinutes(10));
        var orchestrator = new CaptureOrchestrator(service, queue, new FakeInterfaceProvider("eth0", "wlan0"));

        return (orchestrator, service, queue);
    }

    [Fact]
    public void GetInterfaces는_제공자의_목록을_그대로_넘긴다()
    {
        var (orchestrator, _, _) = Build();
        using var _o = orchestrator;

        Assert.Equal(["eth0", "wlan0"], orchestrator.GetInterfaces());
    }

    [Fact]
    public void StartCapture는_새_세션을_열고_서비스를_시작한다()
    {
        var (orchestrator, service, _) = Build();
        using var _o = orchestrator;

        orchestrator.StartCapture("eth0");

        Assert.NotNull(orchestrator.CurrentSession);
        Assert.Equal(CaptureState.Capturing, orchestrator.CurrentSession!.State);
        Assert.Equal("eth0", service.StartedInterface);
    }

    [Fact]
    public void 이미_캡처_중이면_StartCapture가_거부된다()
    {
        var (orchestrator, _, _) = Build();
        using var _o = orchestrator;
        orchestrator.StartCapture("eth0");

        Assert.Throws<InvalidOperationException>(() => orchestrator.StartCapture("wlan0"));
    }

    [Fact]
    public void 디바이스를_못_열면_세션을_남기지_않는다()
    {
        var (orchestrator, service, _) = Build();
        using var _o = orchestrator;
        service.StartThrows = new InvalidOperationException("권한 없음");

        Assert.Throws<InvalidOperationException>(() => orchestrator.StartCapture("eth0"));

        // "캡처 중인데 패킷이 안 들어오는" 유령 상태로 남으면 안 된다
        Assert.Null(orchestrator.CurrentSession);
    }

    [Fact]
    public void 캡처된_패킷은_배치로_전달된다()
    {
        var (orchestrator, service, queue) = Build();
        using var _o = orchestrator;
        var batches = new List<IReadOnlyList<CapturedPacket>>();
        orchestrator.BatchReady += (_, batch) => batches.Add(batch);

        orchestrator.StartCapture("eth0");
        service.Emit(1);
        service.Emit(2);
        queue.FlushNow();

        var batch = Assert.Single(batches);
        Assert.Equal([1, 2], batch.Select(p => p.Number));
    }

    [Fact]
    public void 큐가_넘치면_세션의_폐기_카운트가_오른다()
    {
        var (orchestrator, service, _) = Build(capacity: 2);
        using var _o = orchestrator;
        orchestrator.StartCapture("eth0");

        service.Emit(1);
        service.Emit(2);
        service.Emit(3);   // 버려진다
        service.Emit(4);   // 버려진다

        Assert.Equal(2, orchestrator.CurrentSession!.DroppedPacketCount);
    }

    [Fact]
    public void StopCapture는_큐에_남은_패킷을_먼저_흘려보낸_뒤_세션을_닫는다()
    {
        var (orchestrator, service, _) = Build();
        using var _o = orchestrator;
        var received = new List<CapturedPacket>();
        orchestrator.BatchReady += (_, batch) => received.AddRange(batch);

        orchestrator.StartCapture("eth0");
        service.Emit(1);
        orchestrator.StopCapture();

        // 순서가 반대면 마지막 배치가 "정지된 세션" 예외를 맞는다
        Assert.Single(received);
        Assert.Equal(CaptureState.Stopped, orchestrator.CurrentSession!.State);
    }

    [Fact]
    public void StopCapture는_멱등이다()
    {
        var (orchestrator, _, _) = Build();
        using var _o = orchestrator;
        orchestrator.StartCapture("eth0");

        orchestrator.StopCapture();
        orchestrator.StopCapture();

        Assert.Equal(CaptureState.Stopped, orchestrator.CurrentSession!.State);
    }

    [Fact]
    public void 일시정지하면_서비스와_세션_상태가_함께_바뀐다()
    {
        var (orchestrator, service, _) = Build();
        using var _o = orchestrator;
        orchestrator.StartCapture("eth0");

        orchestrator.PauseCapture();

        Assert.True(service.IsPaused);
        Assert.Equal(CaptureState.Paused, orchestrator.CurrentSession!.State);

        orchestrator.ResumeCapture();

        Assert.False(service.IsPaused);
        Assert.Equal(CaptureState.Capturing, orchestrator.CurrentSession.State);
    }

    [Fact]
    public void 정지_후_다시_시작하면_새_세션이_만들어진다()
    {
        var (orchestrator, _, _) = Build();
        using var _o = orchestrator;
        orchestrator.StartCapture("eth0");
        var first = orchestrator.CurrentSession!.Id;
        orchestrator.StopCapture();

        orchestrator.StartCapture("eth0");

        // FR-011 — 정지된 세션은 재개하지 않는다
        Assert.NotEqual(first, orchestrator.CurrentSession!.Id);
    }

    [Fact]
    public void 캡처_중_ClearSession은_거부된다()
    {
        var (orchestrator, _, _) = Build();
        using var _o = orchestrator;
        orchestrator.StartCapture("eth0");

        Assert.Throws<InvalidOperationException>(orchestrator.ClearSession);
    }
}
