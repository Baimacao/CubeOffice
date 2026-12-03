using FluentJalium.Themes;
using Jalium.UI;
using Jalium.UI.Media;
using Jalium.Works.Sdk.UI;

namespace CubeOffice.App;

public partial class CubeOfficeApplication : Application
{
    /// <summary>
    /// 外壳样式表的占位符到 Works 色键的映射。
    ///
    /// 这里刻意不再造第二套色名：外壳和文档区共用 <c>Works.*</c> 那 43 个键。
    /// 之前我建过一套 Astra.* 并行色板，结果是同一个"机身色"存在两个键里、
    /// 改一个忘一个，启动就抛 KeyNotFound。一套词表就够。
    /// </summary>
    private static readonly Dictionary<string, string> ShellPlaceholders = new(StringComparer.Ordinal)
    {
        ["@ink"] = "Works.Ink",
        ["@secondary"] = "Works.Secondary",
        ["@muted"] = "Works.Muted",
        ["@accent"] = "Works.Accent",
        ["@rail"] = "Works.Rail",
        ["@paper"] = "Works.Paper",
        ["@line"] = "Works.Line",
        ["@stage"] = "Works.Stage",
    };

    /// <summary>
    /// 外壳要改写的 FluentJalium 令牌。左边是 Works 色键，右边是 FluentJalium 发布的原名。
    ///
    /// 为什么需要这一层：FluentJalium 只发布 WinUI 那套灰。深色下 SelectedBackgroundSurface 走的是
    /// TabViewItemHeaderBackgroundSelected → SolidBackgroundFillColorTertiary = #282828，比我们的机身亮两级，
    /// 和"选中标签与工具栏同色"的规则冲突。这些令牌只能经 FluentThemeManager 改——它持有调色板对象，
    /// 原地改色不会断开模板里的引用。
    ///
    /// 只动三类：容器底色、分隔线、文字。控件的填充、描边、悬停态一概不动，
    /// 那是 Fluent 的手感，改了就是自绘冒充。
    /// </summary>
    private static readonly (string WorksKey, string TargetKey)[] ShellTokens =
    [
        // 选中标签的填充（模板里叫 SelectedBackgroundSurface）
        ("Works.Paper", "SolidBackgroundFillColorTertiaryBrush"),
        // 标签条下那条 1px 线，以及各处分隔线
        ("Works.Line", "CardStrokeColorDefaultBrush"),
        ("Works.Line", "DividerStrokeColorDefaultBrush"),
        // 文字
        ("Works.Ink", "TextFillColorPrimaryBrush"),
        ("Works.Secondary", "TextFillColorSecondaryBrush"),
        ("Works.Muted", "TextFillColorTertiaryBrush"),
        // 强调色：FluentSelectorBar 的选中药丸取自 AccentFillColorDefault
        ("Works.Accent", "AccentFillColorDefaultBrush"),
        ("Works.Accent", "AccentTextFillColorPrimaryBrush"),
    ];

    /// <summary>CSS 自己的 at-rule，不是我们的颜色占位符。列举而非前缀匹配：
    /// 占位符名单是封闭的，未知的 @ 词仍然要报错，否则新占位符拼错了会静默失效。</summary>
    private static readonly HashSet<string> CssAtRules = new(StringComparer.Ordinal)
    {
        "keyframes", "starting-style", "media", "supports", "font-face",
        "import", "charset", "layer", "container", "namespace", "property",
    };

    private ResourceDictionary? _palette;
    private WorksAppearanceMode? _mode;

    public CubeOfficeApplication()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 装上外壳样式表。文件缺失时报错但不阻断启动，免得一处样式问题让整个程序起不来。
    /// </summary>
    private void LoadShellStyles()
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "Themes", "Shell.css");
        if (!System.IO.File.Exists(path))
        {
            Console.Error.WriteLine("[CubeOffice] 外壳样式表缺失：" + path);
            return;
        }

        var css = ResolveShellCss(System.IO.File.ReadAllText(path), _palette);

        var diagnostics = Jalium.UI.Styling.CssAuthoring.AnalyzeStyleSheet(css);
        foreach (var diagnostic in diagnostics)
            Console.Error.WriteLine("[CubeOffice] 样式表诊断：" + diagnostic);

        StyleSheets.Clear();
        StyleSheets.Add(Jalium.UI.Styling.CssStyleSheet.Parse(css, "Shell.css"));
    }

    /// <summary>
    /// 把样式表里的 @ 占位符换成当前色板的色值。
    /// 认不出的占位符直接抛：静默保留会让整条 CSS 规则失效，而界面看起来只是"没生效"，
    /// 查起来要花掉一整天（12-03 就是这么过去的）。
    /// </summary>
    private static string ResolveShellCss(string css, ResourceDictionary? palette)
    {
        if (palette is null)
            throw new InvalidOperationException("解析外壳样式表时色板还没装好，调用顺序错了。");

        var result = css;
        foreach (var (placeholder, key) in ShellPlaceholders)
        {
            if (palette[key] is not SolidColorBrush brush)
                throw new InvalidOperationException($"色板里 {key} 不是画刷，外壳样式表用到了 {placeholder}。");

            result = result.Replace(placeholder, ToCss(brush.Color), StringComparison.Ordinal);
        }

        // 漏网的 @ 说明有人加了新占位符却没登记，不能放过。
        // 但要先跳过 CSS 自己的 at-rule：@keyframes / @starting-style / @media 这些长得一样，
        // 它们不是占位符。第一版没区分，写了 @keyframes 就把自己拦在启动失败上。
        foreach (System.Text.RegularExpressions.Match match in
                 System.Text.RegularExpressions.Regex.Matches(result, "@([a-z][a-z-]*)"))
        {
            if (CssAtRules.Contains(match.Groups[1].Value)) continue;
            throw new InvalidOperationException(
                $"外壳样式表里有未登记的占位符 @{match.Groups[1].Value}，在 ShellPlaceholders 里补一条。");
        }

        return result;
    }

    /// <summary>
    /// 切换 CubeOffice 外观。四件事必须一起做，少一件就会出现"一半深一半浅"：
    /// 1. FluentJalium 换主题（它自己的调色板原地改色）；
    /// 2. 换掉 Works 的 43 个色键（否则编辑器内部不动）；
    /// 3. 把外壳色阶灌进 FluentJalium 的令牌（否则标签条还是 WinUI 的 #282828）；
    /// 4. 重新解析外壳样式表（否则 CSS 驱动的部分还是旧颜色）。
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

        // 顺序不能换。OverrideBrush 内部会调 RefreshPalette，把调色板按当前主题重刷一遍，
        // 那一步会覆盖我们先灌进去的颜色。所以灌必须在 ApplyTheme 之后。
        ApplyShellTokens(palette);

        _mode = effective;
        LoadShellStyles();
        return true;
    }

    /// <summary>
    /// 把外壳色阶灌进 FluentJalium 的调色板。调色板里没有 Works.* 这些键，
    /// 所以先读我们自己的字典，再按 <see cref="ShellTokens"/> 写进它的令牌。
    /// </summary>
    private static void ApplyShellTokens(ResourceDictionary palette)
    {
        foreach (var (worksKey, targetKey) in ShellTokens)
        {
            if (palette[worksKey] is SolidColorBrush brush)
                FluentThemeManager.OverrideBrush(targetKey, brush.Color);
            else
                throw new InvalidOperationException($"色板里 {worksKey} 不是画刷，外壳令牌 {targetKey} 无法注入。");
        }
    }

    /// <summary>画刷颜色转 CSS 十六进制。带 alpha，否则半透明的选中色会变成不透明的。</summary>
    private static string ToCss(Color color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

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

    /// <summary>
    /// 启动自检：动效令牌必须真的能被读到，而且必须读回设计值。
    /// 只验证"文件编进去了"是不够的——上一版 CSS 诊断对任何错误输入都报零问题，
    /// 那种检查给的是假安全感。这里要求四个时长逐个读回并比对毫秒数，
    /// 读不到或值不对都抛，不允许静默降级成框架默认的 180ms。
    /// </summary>
    internal void VerifyMotionTokens()
    {
        var expected = new (string Key, double Milliseconds)[]
        {
            ("CubeMotion.Fast", 83),
            ("CubeMotion.Normal", 167),
            ("CubeMotion.Slow", 250),
            ("CubeMotion.Slower", 333),
        };

        foreach (var (key, milliseconds) in expected)
        {
            if (TryFindResource(key) is not Duration duration || !duration.HasTimeSpan)
                throw new InvalidOperationException($"动效令牌 {key} 读不到或不是 Duration。Motion.jalxaml 没被合并？");

            var actual = duration.TimeSpan.TotalMilliseconds;
            if (Math.Abs(actual - milliseconds) > 0.5)
                throw new InvalidOperationException($"动效令牌 {key} 读回 {actual:0.##}ms，设计要求 {milliseconds}ms。");
        }

        if (TryFindResource("CubeMotion.Ease") is not TransitionTimingFunction)
            throw new InvalidOperationException("动效令牌 CubeMotion.Ease 读不到或不是 TransitionTimingFunction。");
    }

    internal WorksAppearanceMode Appearance => _mode ?? WorksAppearanceMode.Light;

    /// <summary>启动时套用一次，让 Works 色键、外壳令牌与 FluentJalium 主题落在同一档。</summary>
    internal void ApplyStartupAppearance()
    {
        _mode = null;
        ApplyAppearance(WorksAppearanceMode.Light);
    }
}