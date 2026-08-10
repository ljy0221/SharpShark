using System.Collections.Concurrent;
using SharpShark.Domain.Capture;

namespace SharpShark.App.Capture;

/// <summary>
/// 캡처 스레드와 UI 스레드 사이의 완충 장치 (IF-10, NFR-001/002).
///
/// 캡처 스레드는 초당 수천 건씩 <see cref="TryEnqueue"/>를 호출한다.
/// 그때마다 UI를 건드리면 화면이 멈추므로, 여기서 모아뒀다가
/// 일정 간격(기본 100ms)마다 <see cref="BatchReady"/>로 한 번에 넘긴다.
/// </summary>
public sealed class PacketBatchQueue : IDisposable
{
    /// <summary>기본 배치 주기. 사람 눈에 실시간으로 보이면서 UI 부하는 낮은 값.</summary>
    public static readonly TimeSpan DefaultFlushInterval = TimeSpan.FromMilliseconds(100);

    private readonly ConcurrentQueue<CapturedPacket> _queue = new();
    private readonly TimeSpan _flushInterval;
    private readonly Timer _timer;
    private readonly Lock _flushGate = new();

    // ConcurrentQueue.Count는 스냅샷이라 용량 검사에 쓰면 경쟁 조건이 생긴다.
    // Interlocked로 직접 센다.
    private int _count;
    private bool _disposed;

    /// <summary>큐가 담을 수 있는 최대 패킷 수. 넘치면 새 패킷을 버린다.</summary>
    public int Capacity { get; }

    public int Count => Volatile.Read(ref _count);

    public bool IsRunning { get; private set; }

    /// <summary>
    /// 모인 패킷을 배치로 넘긴다.
    /// <b>Timer 스레드에서 발생한다</b> — 구독자가 UI를 만지려면 Dispatcher로 마샬링해야 한다.
    /// </summary>
    public event EventHandler<IReadOnlyList<CapturedPacket>>? BatchReady;

    public PacketBatchQueue(int capacity = 10_000, TimeSpan? flushInterval = null)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));

        Capacity = capacity;
        _flushInterval = flushInterval ?? DefaultFlushInterval;

        if (_flushInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(flushInterval));

        // 정지 상태로 만들어두고 Start()에서 깨운다.
        _timer = new Timer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// 패킷을 큐에 넣는다. 다중 생산자 안전.
    /// </summary>
    /// <returns>
    /// 큐가 가득 차 패킷을 버렸으면 false.
    /// <b>false를 받은 호출자가 dropped 카운트를 올릴 책임을 진다</b>
    /// (<see cref="CaptureSession.IncrementDropped"/>).
    /// </returns>
    public bool TryEnqueue(CapturedPacket packet)
    {
        // 먼저 자리를 예약하고, 넘치면 되돌린다.
        // Count를 읽고 나서 Enqueue하면 그 사이에 다른 스레드가 끼어들어 용량을 넘길 수 있다.
        if (Interlocked.Increment(ref _count) > Capacity)
        {
            Interlocked.Decrement(ref _count);
            return false;
        }

        _queue.Enqueue(packet);
        return true;
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        IsRunning = true;
        _timer.Change(_flushInterval, _flushInterval);
    }

    /// <summary>주기적 배치 발행을 멈춘다. 큐에 남은 패킷은 그대로 둔다.</summary>
    public void Stop()
    {
        IsRunning = false;
        _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// 주기를 기다리지 않고 지금 있는 패킷을 즉시 발행한다.
    /// 캡처를 정지할 때 큐에 남은 패킷을 흘려보내는 용도.
    /// </summary>
    public void FlushNow() => Flush();

    private void Flush()
    {
        // Timer 콜백은 이전 콜백이 끝나기 전에 다시 들어올 수 있다.
        // 겹쳐 들어오면 같은 배치를 두 번 쪼개 보내게 되므로 한 번에 하나만 통과시킨다.
        // 이미 누가 비우고 있다면 이번 tick은 건너뛴다 — 다음 tick에 어차피 다시 온다.
        if (!_flushGate.TryEnter()) return;

        try
        {
            var batch = new List<CapturedPacket>();

            // 비우는 도중에도 생산자는 계속 넣는다. 지금 꺼낼 수 있는 만큼만 가져가고
            // 나머지는 다음 배치로 넘긴다 (무한 루프 방지).
            var drainLimit = Count;
            while (batch.Count < drainLimit && _queue.TryDequeue(out var packet))
            {
                Interlocked.Decrement(ref _count);
                batch.Add(packet);
            }

            if (batch.Count > 0)
                BatchReady?.Invoke(this, batch);
        }
        finally
        {
            _flushGate.Exit();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();
        _timer.Dispose();
    }
}
