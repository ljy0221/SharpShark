namespace SharpShark.Domain.Abstractions;

/// <summary>사용 가능한 네트워크 인터페이스 목록을 제공하는 추상화</summary>
public interface INetworkInterfaceProvider
{
    IReadOnlyList<string> GetAvailableInterfaces();
}