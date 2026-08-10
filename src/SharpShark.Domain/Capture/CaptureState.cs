namespace SharpShark.Domain.Capture;

/// <summary>
/// 캡처 작업 상태.
///
/// 허용되는 전이:
///   Idle ──► Capturing ◄──► Paused
///              │              │
///              └──────┬───────┘
///                     ▼
///                  Stopped   (종착점 — 같은 세션을 재개할 수 없다, FR-011)
/// </summary>
public enum CaptureState
{
    /// <summary>세션은 만들어졌으나 아직 캡처를 시작하지 않았다.</summary>
    Idle,

    /// <summary>패킷을 수집하고 있다.</summary>
    Capturing,

    /// <summary>세션은 살아 있지만 패킷 수신을 멈췄다 (FR-012).</summary>
    Paused,

    /// <summary>캡처가 끝났다. 수집된 패킷은 분석용으로 남아 있다.</summary>
    Stopped
}
