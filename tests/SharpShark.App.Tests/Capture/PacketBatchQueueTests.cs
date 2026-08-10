using SharpShark.App.Capture;
using SharpShark.Domain.Capture;

namespace SharpShark.App.Tests.Capture;

public class PacketBatchQueueTests
{
    private static CapturedPacket Packet(int number) => new()
    {
        Number = number,
        CapturedAt = DateTime.UtcNow,
        RawData = [0x00]
    };

    /// <summary>Timer를 기다리지 않도록 수동 Flush만 쓰는 큐</summary>
    private static PacketBatchQueue ManualQueue(int capacity = 10)
        => new(capacity, TimeSpan.FromMinutes(10));

    [Fact]
    public void 넣은_패킷_수만큼_Count가_오른다()
    {
        using var queue = ManualQueue();

        Assert.True(queue.TryEnqueue(Packet(1)));
        Assert.True(queue.TryEnqueue(Packet(2)));

        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void 용량을_넘으면_false를_반환하고_패킷을_버린다()
    {
        using var queue = ManualQueue(capacity: 2);

        Assert.True(queue.TryEnqueue(Packet(1)));
        Assert.True(queue.TryEnqueue(Packet(2)));
        Assert.False(queue.TryEnqueue(Packet(3)));

        // 거부된 패킷이 Count를 올려놓고 가면 안 된다
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void FlushNow는_모인_패킷을_한_배치로_발행한다()
    {
        using var queue = ManualQueue();
        var batches = new List<IReadOnlyList<CapturedPacket>>();
        queue.BatchReady += (_, batch) => batches.Add(batch);

        queue.TryEnqueue(Packet(1));
        queue.TryEnqueue(Packet(2));
        queue.FlushNow();

        var batch = Assert.Single(batches);
        Assert.Equal([1, 2], batch.Select(p => p.Number));
    }

    [Fact]
    public void Flush_후에는_큐가_비고_다시_채울_수_있다()
    {
        using var queue = ManualQueue(capacity: 2);
        queue.TryEnqueue(Packet(1));
        queue.TryEnqueue(Packet(2));

        queue.FlushNow();

        Assert.Equal(0, queue.Count);
        Assert.True(queue.TryEnqueue(Packet(3)));
    }

    [Fact]
    public void 빈_큐를_Flush하면_이벤트가_발생하지_않는다()
    {
        using var queue = ManualQueue();
        var raised = 0;
        queue.BatchReady += (_, _) => raised++;

        queue.FlushNow();

        Assert.Equal(0, raised);
    }

    [Fact]
    public void 패킷은_넣은_순서대로_나온다()
    {
        using var queue = ManualQueue(capacity: 100);
        IReadOnlyList<CapturedPacket>? received = null;
        queue.BatchReady += (_, batch) => received = batch;

        for (var i = 1; i <= 50; i++)
            queue.TryEnqueue(Packet(i));
        queue.FlushNow();

        Assert.Equal(Enumerable.Range(1, 50), received!.Select(p => p.Number));
    }

    [Fact]
    public async Task Start하면_주기마다_배치가_발행된다()
    {
        using var queue = new PacketBatchQueue(capacity: 100, flushInterval: TimeSpan.FromMilliseconds(20));
        var received = new TaskCompletionSource<IReadOnlyList<CapturedPacket>>();
        queue.BatchReady += (_, batch) => received.TrySetResult(batch);

        queue.TryEnqueue(Packet(1));
        queue.Start();

        var batch = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal([1], batch.Select(p => p.Number));
    }

    [Fact]
    public async Task Stop하면_더_이상_배치가_발행되지_않는다()
    {
        using var queue = new PacketBatchQueue(capacity: 100, flushInterval: TimeSpan.FromMilliseconds(20));
        var batchCount = 0;
        queue.BatchReady += (_, _) => Interlocked.Increment(ref batchCount);

        queue.Start();
        await Task.Delay(100);
        queue.Stop();

        var countAfterStop = Volatile.Read(ref batchCount);
        queue.TryEnqueue(Packet(1));
        await Task.Delay(100);

        Assert.Equal(countAfterStop, Volatile.Read(ref batchCount));
        Assert.Equal(1, queue.Count); // 남은 패킷은 큐에 그대로 있다
    }

    [Fact]
    public void 여러_스레드가_동시에_넣어도_용량을_넘지_않는다()
    {
        const int capacity = 500;
        using var queue = ManualQueue(capacity);
        var accepted = 0;

        Parallel.For(0, 2_000, i =>
        {
            if (queue.TryEnqueue(Packet(i)))
                Interlocked.Increment(ref accepted);
        });

        Assert.Equal(capacity, accepted);
        Assert.Equal(capacity, queue.Count);
    }

    [Fact]
    public async Task 생산과_소비가_겹쳐도_패킷을_잃거나_중복하지_않는다()
    {
        const int total = 5_000;
        using var queue = new PacketBatchQueue(capacity: total, flushInterval: TimeSpan.FromMinutes(10));

        var drained = new List<int>();
        queue.BatchReady += (_, batch) => drained.AddRange(batch.Select(p => p.Number));

        var producer = Task.Run(() =>
        {
            for (var i = 1; i <= total; i++)
                queue.TryEnqueue(Packet(i));
        });

        // 생산 중에도 계속 비운다
        while (!producer.IsCompleted)
            queue.FlushNow();

        await producer;
        queue.FlushNow();

        Assert.Equal(total, drained.Count);
        Assert.Equal(Enumerable.Range(1, total), drained);
    }

    [Fact]
    public void 용량은_1_이상이어야_한다()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketBatchQueue(capacity: 0));
    }

    [Fact]
    public void Dispose_후_Start는_거부된다()
    {
        var queue = ManualQueue();
        queue.Dispose();

        Assert.Throws<ObjectDisposedException>(queue.Start);
    }
}
