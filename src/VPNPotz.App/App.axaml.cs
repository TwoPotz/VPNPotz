using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using VPNPotz.Core;

namespace VPNPotz.App;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var store = new SettingsStore(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VPNPotz", "settings.json"));
            var saved = store.Load();
            var vpn = new WindscribeClient(new ProcessRunner());
            if (File.Exists(saved.WindscribePath)) vpn.ExePath = saved.WindscribePath;
            var riot = new RiotLauncher { ExePath = File.Exists(saved.RiotPath) ? saved.RiotPath : RiotClientLocator.FindInstalled() };
            var session = new LoginSession(vpn, new IpInfoClient(IpInfoClient.CreateHttpClient()), riot, TimeSpan.FromSeconds(2));

            desktop.MainWindow = new MainWindow(new MainViewModel(vpn, session, store))
            {
                WindscribePicked = path => { vpn.ExePath = path; store.Save(store.Load() with { WindscribePath = path }); },
                RiotPicked = path => { riot.ExePath = path; store.Save(store.Load() with { RiotPath = path }); },
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
