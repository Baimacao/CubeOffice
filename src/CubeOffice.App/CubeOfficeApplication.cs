using Jalium.UI;
using Jalium.UI.Controls;
using Jalium.UI.Controls.Themes;
using Jalium.Works.Sdk.UI;

namespace CubeOffice.App;

public partial class CubeOfficeApplication : Application
{
    private ResourceDictionary? _palette;
    private WorksAppearanceMode? _mode;

    public CubeOfficeApplication() => InitializeComponent();

    protected override void OnStartup(StartupEventArgs e)
    {
        ApplyAppearance(WorksAppearanceMode.Light);
        MainWindow = new CubeOfficeWindow();
        base.OnStartup(e);
    }

    /// <summary>
    /// 切换外观。色板是 Works 的 57 个 Works.* 键，由 CubeOffice 自己的字典覆盖。
    /// 返回是否真的变了（重复设置同一模式不再重建字典）。
    /// </summary>
    internal bool ApplyAppearance(WorksAppearanceMode preference)
    {
        var effective = SystemParameters.HighContrast ? WorksAppearanceMode.HighContrast : preference;
        if (_mode == effective && Equals(ResourceDictionary.CurrentThemeKey, effective.ToString()))
            return false;

        ThemeManager.ApplyTheme(effective == WorksAppearanceMode.Light ? ThemeVariant.Light : ThemeVariant.Dark);
        ResourceDictionary.CurrentThemeKey = effective.ToString();

        var palette = new ResourceDictionary
        {
            Source = new Uri("Themes/Palette.jalxaml", UriKind.Relative),
        };

        var dictionaries = Resources.MergedDictionaries;
        var index = _palette is null ? -1 : dictionaries.IndexOf(_palette);
        if (index < 0) dictionaries.Add(palette);
        else dictionaries[index] = palette;

        _palette = palette;
        _mode = effective;
        return true;
    }
}
