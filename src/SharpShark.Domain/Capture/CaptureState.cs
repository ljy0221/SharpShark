namespace SharpShark.Domain.Capture;
/// <summary>캡처 작업 상태를 나타내는 열거형</summary>
public enum CaptureState
{
    Idle,
    Capturing,
    Stopped
}