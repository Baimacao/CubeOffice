using Jalium.UI;

namespace CubeOffice.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var builder = AppBuilder.CreateBuilder(args);
        using var host = builder.Build();
        host.UseApplication<CubeOfficeApplication>();
        return host.Run(args);
    }
}
