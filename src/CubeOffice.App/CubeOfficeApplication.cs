using FluentJalium.Themes;
using Jalium.UI;
using Jalium.Works.Sdk.UI;

namespace CubeOffice.App;

public partial class CubeOfficeApplication : Application
{
    private ResourceDictionary? _palette;
    private WorksAppearanceMode? _mode;

    public CubeOfficeApplication()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 装上外壳样式表。我们的界面用 CSS 描述，Works 编辑器内部仍走 57 个 Works.* 色键。
    /// 文件缺失时报错但不阻断启动，免得一处样式问题让整个程序起不来。
    /// </summary>
    private void LoadShellStyles(WorksAppearanceMode mode)
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "Themes", "Shell.css");
        if (!System.IO.File.Exists(path))
        {
            Console.Error.WriteLine("[CubeOffice] 外壳样式表缺失：" + path);
            return;
        }

        var css = ResolveShellColors(System.IO.File.ReadAllText(path), mode);

        var diagnostics = Jalium.UI.Styling.CssAuthoring.AnalyzeStyleSheet(css);
        foreach (var diagnostic in diagnostics)
            Console.Error.WriteLine("[CubeOffice] 样式表诊断：" + diagnostic);

        StyleSheets.Clear();
        StyleSheets.Add(Jalium.UI.Styling.CssStyleSheet.Parse(css, "Shell.css"));
    }

    /// <summary>
    /// 把样式表里的颜色占位符换成当前主题的色值。
    /// 不在 CSS 里写死颜色：深色主题下那些地方不会跟随（实测踩过）。
    /// </summary>
    private static string ResolveShellColors(string css, WorksAppearanceMode mode)
    {
        var (ink, secondary, muted, hover, accent) = mode switch
        {
            WorksAppearanceMode.Light => ("#16181D", "#4A4F58", "#7C838F", "#EFF0F3", "#2B5FD9"),
            WorksAppearanceMode.Dark => ("#E8EAEE", "#A8AFBB", "#7C838F", "#262A31", "#6E9BFF"),
            _ => ("#FFFFFF", "#F3F3F3", "#D8D8D8", "#1A1A1A", "#FFEB68"),
        };

        return css
            .Replace("@ink", ink)
            .Replace("@secondary", secondary)
            .Replace("@muted", muted)
            .Replace("@hover", hover)
            .Replace("@accent", accent);
    }

    /// <summary>
    /// 切换 CubeOffice 外观。Works 的 57 个 Works.* 色键由我们自己的字典覆盖，
    /// 覆盖字典必须合并在 Works 产品主题之后，否则会被上游默认值压回去。
    /// 返回是否真的变了。
    /// </summary>
    internal bool ApplyAppearance(WorksAppearanceMode preference)
    {
        var effective = SystemParameters.HighContrast ? WorksAppearanceMode.HighContrast : preference;
        if (_mode == effective) return false;

        FluentThemeManager.ApplyTheme(effective == WorksAppearanceMode.Light
            ? FluentThemeVariant.Light
            : FluentThemeVariant.Dark);

        var paletteFile = effective switch
        {
            WorksAppearanceMode.Light => "Themes/Palette.Light.jalxaml",
            WorksAppearanceMode.Dark => "Themes/Palette.Dark.jalxaml",
            _ => "Themes/Palette.HighContrast.jalxaml",
        };

        var palette = LoadPalette(paletteFile);

        // 必须整块换掉而不是原地改色：Works 模板用 DynamicResource 订阅键名，
        // 只有字典对象被换掉时键值查找才会重走一遍。
        var dictionaries = Resources.MergedDictionaries;
        if (_palette is not null) dictionaries.Remove(_palette);
        dictionaries.Add(palette);

        _palette = palette;
        _mode = effective;

        LoadShellStyles(effective);
        _palette = palette;
        _mode = effective;
        return true;
    }

    /// <summary>
    /// 加载色板。三份色板在 Application.jalxaml 里都已预先合并，
    /// 这里按文件名找回那一份并复制键值。
    /// 不能用 new ResourceDictionary { Source = 相对 Uri }：那些 jalxaml 编进了程序集，
    /// 运行期按磁盘相对路径解析会拿到空字典（实测 Contains 返回 False）。
    /// </summary>
    private static ResourceDictionary LoadPalette(string relativePath)
    {
        var fileName = relativePath.Split('/').Last();
        foreach (var merged in Current!.Resources.MergedDictionaries)
        {
            var source = merged.Source?.OriginalString ?? string.Empty;
            if (!source.EndsWith(fileName, StringComparison.OrdinalIgnoreCase)) continue;

            var copy = new ResourceDictionary();
            foreach (var key in merged.Keys) copy[key] = merged[key];
            return copy;
        }

        throw new InvalidOperationException($"找不到色板 {relativePath}。三种主题都必须在 Application.jalxaml 里预先合并。");
    }

    internal WorksAppearanceMode Appearance => _mode ?? WorksAppearanceMode.Light;

    /// <summary>启动时套用一次，让 Works 色键与 FluentJalium 主题落在同一档。</summary>
    internal void ApplyStartupAppearance()
    {
        _mode = null;
        ApplyAppearance(WorksAppearanceMode.Light);
    }
}
