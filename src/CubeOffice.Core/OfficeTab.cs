namespace CubeOffice.Core;

/// <summary>一个已打开的文档标签。纯数据，不引用任何 UI 类型。</summary>
public sealed class OfficeTab
{
    public required string Id { get; init; }
    public required string Title { get; set; }
    public required string DocumentPath { get; set; }
    public OfficeDocumentKind Kind { get; init; }
    public bool IsModified { get; set; }
    public bool HasBeenSavedOnce { get; set; }

    /// <summary>标签外观的三种状态：已保存 / 已修改 / 从未保存过。</summary>
    public OfficeTabState State => !HasBeenSavedOnce
        ? OfficeTabState.NeverSaved
        : IsModified ? OfficeTabState.Modified : OfficeTabState.Saved;
}
