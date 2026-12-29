using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using VPNPotz.Core;

namespace VPNPotz.App;

public partial class MainWindow : Window
{
    readonly MainViewModel vm;
    bool closing;

    public Action<string>? WindscribePicked { get; init; }
    public Action<string>? RiotPicked { get; init; }

    // Solo para el previsualizador de XAML.
    public MainWindow() : this(null!) { }

    public MainWindow(MainViewModel vm)
    {
        DataContext = this.vm = vm;
        InitializeComponent();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        await vm.LoadAsync();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!vm.MustCleanUp) return;
        e.Cancel = true;
        if (closing) return;
        closing = true;
        var clean = await vm.CleanUpAsync();
        closing = false;
        if (clean) Close();
    }

    async void OnReload(object? s, RoutedEventArgs e) => await vm.LoadAsync();
    async void OnStart(object? s, RoutedEventArgs e) => await vm.StartAsync();
    async void OnFinish(object? s, RoutedEventArgs e) => await vm.FinishAsync();
    void OnCancel(object? s, RoutedEventArgs e) => vm.Cancel();
    async void OnDownload(object? s, RoutedEventArgs e) => await Launcher.LaunchUriAsync(new Uri("https://windscribe.com/download"));

    async void OnPickWindscribe(object? s, RoutedEventArgs e)
    {
        if (await PickAsync("windscribe-cli.exe") is not { } path) return;
        WindscribePicked?.Invoke(path);
        await vm.LoadAsync();
    }

    async void OnPickRiot(object? s, RoutedEventArgs e)
    {
        if (await PickAsync("RiotClientServices.exe") is not { } path) return;
        RiotPicked?.Invoke(path);
        await vm.StartAsync();
    }

    async Task<string?> PickAsync(string exe)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new()
        {
            Title = $"Elige {exe}",
            FileTypeFilter = [new FilePickerFileType(exe) { Patterns = [exe] }],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }
}
