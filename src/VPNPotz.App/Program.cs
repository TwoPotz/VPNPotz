using Avalonia;

namespace VPNPotz.App;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Dos ventanas a la vez se desconectarían la VPN mutuamente.
        using var single = new Mutex(true, "VPNPotz.SingleInstance", out var first);
        if (first) BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}
