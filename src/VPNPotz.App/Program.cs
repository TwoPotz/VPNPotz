using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using VPNPotz.Core;

namespace VPNPotz.App;

static class Program
{
    [STAThread]
    static void Main()
    {
        // Two windows would disconnect each other's VPN.
        using var single = new Mutex(true, "VPNPotz.SingleInstance", out var first);
        if (!first) return;

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VPNPotz");
        var store = new SettingsStore(Path.Combine(folder, "settings.txt"));
        var saved = store.Load();
        var windscribe = new WindscribeClient(new ProcessRunner());
        if (File.Exists(saved.WindscribePath)) windscribe.ExePath = saved.WindscribePath!;
        var riot = new RiotLauncher { ExePath = File.Exists(saved.RiotPath) ? saved.RiotPath : RiotClientLocator.FindInstalled() };
        var ip = new IpInfoClient(IpInfoClient.CreateHttpClient());
        var wireGuard = new WireGuardClient(new WindowsTunnelHost(), ip, Path.Combine(folder, "tunnels"));
        var vpn = new CombinedVpn(windscribe, wireGuard);
        var session = new LoginSession(vpn, ip, riot, TimeSpan.FromSeconds(2));

        Application.Run(new MainForm(new MainViewModel(vpn, session, store, wireGuard))
        {
            WindscribePicked = path => { windscribe.ExePath = path; store.Save(store.Load() with { WindscribePath = path }); },
            RiotPicked = path => { riot.ExePath = path; store.Save(store.Load() with { RiotPath = path }); },
        });
    }
}
