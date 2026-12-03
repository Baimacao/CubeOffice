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

        var window = new CubeOfficeWindow(args);
        application.MainWindow = window;
        window.Show();
        window.Activate();

        return application.Run();
    }
}
