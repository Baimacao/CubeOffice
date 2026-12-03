using FluentJalium.Themes;
using Jalium.UI;
using Jalium.UI.Controls;
using Jalium.UI.Interop;
using Jalium.UI.Markup;

namespace CubeOffice.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // FluentJalium 要求在任何 JALXAML 解析之前装好 Astra 字典，顺序不能换。
        var renderContext = RenderContext.GetOrCreateCurrent(RenderBackend.Auto);
        renderContext.DefaultRenderingEngine = RenderingEngine.Impeller;
        ThemeLoader.Initialize();

        var application = new CubeOfficeApplication();
        FluentThemeManager.Apply(application, FluentThemeVariant.Light);

        // 启动时把 Works 那 57 个色键也装上。之前只装了 FluentJalium 那半边，
        // Works 一直用上游默认的绿色调，切换主题时两边会不同步。
        application.ApplyStartupAppearance();
        application.VerifyMotionTokens();

        var window = new CubeOfficeWindow(args);
        application.MainWindow = window;
        window.Show();
        window.Activate();

        return application.Run();
    }
}
