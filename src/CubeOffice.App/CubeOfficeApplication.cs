using FluentJalium.Themes;
using Jalium.UI;
using Jalium.Works.Sdk.UI;

namespace CubeOffice.App;

public partial class CubeOfficeApplication : Application
{
    private ResourceDictionary? _palette;
    private WorksAppearanceMode? _mode;

    public CubeOfficeApplication() => InitializeComponent();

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

        var palette = new ResourceDictionary
        {
            Source = new Uri(
                effective == WorksAppearanceMode.Light ? "Themes/Palette.Light.jalxaml" : "Themes/Palette.Dark.jalxaml",
                UriKind.Relative),
        };

        var dictionaries = Resources.MergedDictionaries;
        var index = _palette is null ? -1 : dictionaries.IndexOf(_palette);
        if (index < 0) dictionaries.Add(palette);
        else dictionaries[index] = palette;

        _palette = palette;
        _mode = effective;
        return true;
    }

    internal WorksAppearanceMode Appearance => _mode ?? WorksAppearanceMode.Light;
}
