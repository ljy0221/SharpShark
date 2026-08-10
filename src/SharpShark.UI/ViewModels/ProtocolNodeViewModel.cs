using SharpShark.Domain.Protocols;

namespace SharpShark.UI.ViewModels;

/// <summary>
/// 프로토콜 트리(TreeView)의 노드 하나.
///
/// 계층 노드와 필드 노드를 같은 타입으로 표현한다.
/// TreeView의 HierarchicalDataTemplate이 한 종류만 다루면 되므로 XAML이 단순해진다.
/// </summary>
public sealed class ProtocolNodeViewModel
{
    public string Display { get; }
    public IReadOnlyList<ProtocolNodeViewModel> Children { get; }
    public bool IsExpanded { get; }

    private ProtocolNodeViewModel(
        string display,
        IReadOnlyList<ProtocolNodeViewModel> children,
        bool isExpanded)
    {
        Display = display;
        Children = children;
        IsExpanded = isExpanded;
    }

    /// <summary>디코더가 만든 계층 노드를 TreeView 노드로 바꾼다.</summary>
    public static ProtocolNodeViewModel FromProtocol(ProtocolNode node)
    {
        // 필드들이 자식 노드가 된다
        var children = node.Fields
            .Select(f => new ProtocolNodeViewModel(FieldText(f), [], isExpanded: false))
            .Concat(node.Children.Select(FromProtocol))
            .ToList();

        var header = node.IsMalformed
            ? $"{node.Name}  [Malformed Packet]"
            : string.IsNullOrEmpty(node.Summary) ? node.Name : $"{node.Name}  ({node.Summary})";

        // 계층 노드는 펼친 채로 보여준다 (와이어프레임 WF-01 ④)
        return new ProtocolNodeViewModel(header, children, isExpanded: true);
    }

    /// <summary>"Frame 42: 74 bytes captured" 같은 최상단 요약 노드.</summary>
    public static ProtocolNodeViewModel Frame(int number, int lengthBytes)
        => new($"Frame {number}: {lengthBytes} bytes captured", [], isExpanded: true);

    private static string FieldText(ProtocolField field)
        => field.Description is null
            ? $"{field.Name}: {field.Value}"
            : $"{field.Name}: {field.Value}  — {field.Description}";
}
