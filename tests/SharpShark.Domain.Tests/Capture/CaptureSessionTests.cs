using SharpShark.Domain.Capture;

namespace SharpShark.Domain.Tests.Capture;

public class CaptureSessionTests
{
    private static CapturedPacket Packet(int number) => new()
    {
        Number = number,
        CapturedAt = DateTime.UtcNow,
        RawData = [0x00]
    };

    private static CaptureSession Capturing()
    {
        var session = new CaptureSession("eth0");
        session.MarkCapturing();
        return session;
    }

    [Fact]
    public void 새_세션은_Idle_상태이고_패킷이_비어있다()
    {
        var session = new CaptureSession("eth0");

        Assert.Equal(CaptureState.Idle, session.State);
        Assert.Empty(session.Packets);
        Assert.Equal("eth0", session.InterfaceName);
        Assert.Null(session.StoppedAt);
        Assert.Equal(0, session.TotalPacketCount);
        Assert.Equal(0, session.DroppedPacketCount);
    }

    [Fact]
    public void AddBatch는_기존_패킷_뒤에_이어붙이고_총계를_올린다()
    {
        var session = Capturing();

        session.AddBatch([Packet(1), Packet(2)]);
        session.AddBatch([Packet(3)]);

        Assert.Equal([1, 2, 3], session.Packets.Select(p => p.Number));
        Assert.Equal(3, session.TotalPacketCount);
    }

    [Fact]
    public void Packets는_읽기_전용으로_노출된다()
    {
        var session = Capturing();
        session.AddBatch([Packet(1)]);

        // 내부 List가 그대로 새어나오면 외부에서 컬렉션을 조작할 수 있다
        Assert.IsNotType<List<CapturedPacket>>(session.Packets);
    }

    // --- 상태 전이 ---

    [Fact]
    public void MarkPaused는_캡처_중일_때만_허용된다()
    {
        var session = Capturing();

        session.MarkPaused();

        Assert.Equal(CaptureState.Paused, session.State);
    }

    [Fact]
    public void Idle_상태에서는_일시정지할_수_없다()
    {
        var session = new CaptureSession("eth0");

        Assert.Throws<InvalidOperationException>(session.MarkPaused);
    }

    [Fact]
    public void 일시정지에서_다시_캡처로_돌아갈_수_있다()
    {
        var session = Capturing();
        session.MarkPaused();

        session.MarkCapturing();

        Assert.Equal(CaptureState.Capturing, session.State);
    }

    [Fact]
    public void MarkStopped는_상태를_바꾸고_종료시각을_남긴다()
    {
        var session = Capturing();

        session.MarkStopped();

        Assert.Equal(CaptureState.Stopped, session.State);
        Assert.NotNull(session.StoppedAt);
        Assert.True(session.StoppedAt >= session.StartedAt);
    }

    [Fact]
    public void MarkStopped는_멱등이며_종료시각을_덮어쓰지_않는다()
    {
        var session = Capturing();
        session.MarkStopped();
        var firstStoppedAt = session.StoppedAt;

        session.MarkStopped();

        Assert.Equal(firstStoppedAt, session.StoppedAt);
    }

    [Fact]
    public void 정지된_세션은_재개할_수_없다()
    {
        // FR-011 — 새 캡처는 새 세션으로 시작한다
        var session = Capturing();
        session.MarkStopped();

        Assert.Throws<InvalidOperationException>(session.MarkCapturing);
    }

    [Fact]
    public void 정지된_세션에는_패킷을_추가할_수_없다()
    {
        var session = Capturing();
        session.MarkStopped();

        Assert.Throws<InvalidOperationException>(() => session.AddBatch([Packet(1)]));
    }

    // --- 초기화 (FR-013) ---

    [Fact]
    public void 캡처_중에는_초기화할_수_없다()
    {
        var session = Capturing();

        Assert.Throws<InvalidOperationException>(session.Clear);
    }

    [Fact]
    public void Clear는_패킷과_카운터를_비우고_상태는_유지한다()
    {
        var session = Capturing();
        session.AddBatch([Packet(1)]);
        session.IncrementDropped(5);
        session.MarkStopped();

        session.Clear();

        Assert.Empty(session.Packets);
        Assert.Equal(0, session.TotalPacketCount);
        Assert.Equal(0, session.DroppedPacketCount);
        Assert.Equal(CaptureState.Stopped, session.State);
    }

    [Fact]
    public void 일시정지_상태에서는_초기화할_수_있다()
    {
        var session = Capturing();
        session.AddBatch([Packet(1)]);
        session.MarkPaused();

        session.Clear();

        Assert.Empty(session.Packets);
    }

    // --- 폐기 카운트 ---

    [Fact]
    public void IncrementDropped는_누적된다()
    {
        var session = Capturing();

        session.IncrementDropped(3);
        session.IncrementDropped(2);

        Assert.Equal(5, session.DroppedPacketCount);
    }

    [Fact]
    public void IncrementDropped는_음수를_거부한다()
    {
        var session = Capturing();

        Assert.Throws<ArgumentOutOfRangeException>(() => session.IncrementDropped(-1));
    }
}
