namespace CubeOffice.Core;

public enum OfficeDocumentKind
{
    Word,
    Excel,
    PowerPoint,
    Pdf,
    Notes,
    Unknown,
}

public enum OfficeTabState
{
    Saved,
    Modified,
    NeverSaved,
}

public static class OfficeDocumentKindResolver
{
    /// <summary>按扩展名判定文档类型。不认识的一律 Unknown，不做猜测。</summary>
    public static OfficeDocumentKind FromPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return OfficeDocumentKind.Unknown;
        var ext = Path.GetExtension(path);
        return ext.ToLowerInvariant() switch
        {
            ".docx" or ".docm" or ".dotx" or ".dotm" or ".rtf" or ".odt" => OfficeDocumentKind.Word,
            ".xlsx" or ".xlsm" or ".xltx" or ".xltm" or ".csv" or ".ods" => OfficeDocumentKind.Excel,
            ".pptx" or ".pptm" or ".potx" or ".potm" or ".ppsx" or ".ppsm" or ".odp" => OfficeDocumentKind.PowerPoint,
            ".pdf" => OfficeDocumentKind.Pdf,
            ".jnotes" => OfficeDocumentKind.Notes,
            _ => OfficeDocumentKind.Unknown,
        };
    }
}
