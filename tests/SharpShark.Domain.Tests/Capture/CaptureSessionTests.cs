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

    [Fact]
    public void 새_세션은_Idle_상태이고_패킷이_비어있다()
    {
        var session = new CaptureSession("eth0");

        Assert.Equal(CaptureState.Idle, session.State);
        Assert.Empty(session.Packets);
        Assert.Equal("eth0", session.InterfaceName);
        Assert.Null(session.StoppedAt);
    }

    [Fact]
    public void AddBatch는_기존_패킷_뒤에_이어붙인다()
    {
        var session = new CaptureSession("eth0");

        session.AddBatch([Packet(1), Packet(2)]);
        session.AddBatch([Packet(3)]);

        Assert.Equal([1, 2, 3], session.Packets.Select(p => p.Number));
    }

    [Fact]
    public void Stop은_상태를_Stopped로_바꾸고_종료시각을_남긴다()
    {
        var session = new CaptureSession("eth0");

        session.Stop();

        Assert.Equal(CaptureState.Stopped, session.State);
        Assert.NotNull(session.StoppedAt);
        Assert.True(session.StoppedAt >= session.StartedAt);
    }

    [Fact]
    public void Clear는_패킷만_비우고_상태는_유지한다()
    {
        var session = new CaptureSession("eth0");
        session.AddBatch([Packet(1)]);
        session.Stop();

        session.Clear();

        Assert.Empty(session.Packets);
        Assert.Equal(CaptureState.Stopped, session.State);
    }

    [Fact]
    public void Packets는_읽기_전용으로_노출된다()
    {
        var session = new CaptureSession("eth0");
        session.AddBatch([Packet(1)]);

        // 내부 List가 그대로 새어나오면 외부에서 컬렉션을 조작할 수 있다
        Assert.IsNotType<List<CapturedPacket>>(session.Packets);
    }
}
