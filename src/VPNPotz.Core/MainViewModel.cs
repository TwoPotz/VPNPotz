using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VPNPotz.Core;

public enum AppState { Loading, Unavailable, Ready, Connecting, Active, Disconnecting, Stuck }

public sealed class MainViewModel(IVpnClient vpn, LoginSession session, SettingsStore settings, ILocationImporter? importer = null) : INotifyPropertyChanged
{
    IReadOnlyList<VpnLocation> all = [];
    VpnLocation? selected;
    string searchText = "";
    IpInfo? origin, exit;
    LoginStage stage;
    CancellationTokenSource? cancel;
    Task running = Task.CompletedTask;
    bool closeAnyway, justFinished, leftOn;

    public event PropertyChangedEventHandler? PropertyChanged;
    void Refresh() => PropertyChanged?.Invoke(this, new(null));

    public AppState State { get; private set; } = AppState.Loading;
    public string? Error { get; private set; }
    public bool NeedsWindscribe { get; private set; }
    public bool CanConfirmOff { get; private set; }
    public bool NeedsWireGuard { get; private set; }
    public bool NeedsRiot { get; private set; }

    // --- Locations ---
    public IReadOnlyList<VpnLocation> Locations { get; private set; } = [];

    public VpnLocation? Selected
    {
        get => selected;
        set { selected = value; justFinished = false; Refresh(); }
    }

    /// <summary>The list drops its selection while filtering; that must not drop the user's choice.</summary>
    public VpnLocation? SelectedInList
    {
        get => selected is not null && Locations.Contains(selected) ? selected : null;
        set { if (value is not null && value != selected && CanChoose) Selected = value; }
    }

    public string SearchText
    {
        get => searchText;
        set { searchText = value ?? ""; Filter(); Refresh(); }
    }

    public string? EmptyText => Locations.Count > 0 || all.Count == 0 ? null
        : $"No location matches “{searchText.Trim()}”.";

    void Filter()
    {
        var words = searchText.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        var next = all.Where(l => words.All(w => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            l.SearchText, w, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)).ToList();
        if (!next.SequenceEqual(Locations)) Locations = next;
    }

    // --- View state ---
    public bool CanChoose => State == AppState.Ready;
    public bool CanStart => State == AppState.Ready && selected is not null;
    public bool ShowStart => State is AppState.Ready or AppState.Loading;
    public bool IsConnecting => State == AppState.Connecting;
    public bool IsCancelling => IsConnecting && cancel is { IsCancellationRequested: true };
    public bool CanCancel => IsConnecting && !IsCancelling;
    public bool IsActive => State == AppState.Active;
    public bool IsBusy => State is AppState.Loading or AppState.Connecting or AppState.Disconnecting;
    public bool CanReload => State is AppState.Ready or AppState.Unavailable;
    public bool CanImport => importer is not null && CanReload;
    public bool CanRemove => importer is not null && State == AppState.Ready && selected is { Imported: true };
    public bool IsUnavailable => State == AppState.Unavailable;

    public string Headline => State switch
    {
        AppState.Loading => "Loading cities",
        AppState.Unavailable => NeedsWindscribe ? "Windscribe is missing" : "Windscribe is not responding",
        AppState.Connecting => IsCancelling ? "Cancelling" : $"Connecting to {selected?.City}",
        AppState.Active => "Sign in to Riot",
        AppState.Disconnecting => "Disconnecting the VPN",
        AppState.Stuck => "The VPN may still be on",
        _ when justFinished => "Done. Go play",
        _ => selected is null ? "Choose a city" : $"Log in from {selected.City}",
    };

    public string Detail => State switch
    {
        AppState.Loading => "Asking Windscribe which cities your account can use.",
        AppState.Unavailable => NeedsWindscribe
            ? "Install it, sign in with your free account and try again."
            : "Open Windscribe, make sure you are signed in and try again.",
        AppState.Connecting => "Riot opens only after the new IP is confirmed.",
        AppState.Active => "Once you are in, press “I'm logged in” to go back to your normal connection.",
        AppState.Stuck => leftOn ? "A previous session left it connected. Disconnect before you play." : "Riot was not opened. Disconnect before you play.",
        AppState.Disconnecting => "Going back to your normal connection.",
        _ when justFinished => "The VPN is off. You are playing on your normal connection.",
        _ => selected is null ? "Your Riot login will come from there." : "The VPN is used for the login only. You play on your normal connection.",
    };

    public string OriginText => origin is not null ? Describe(origin) : "Checked when you connect";
    public string ExitText => exit is not null ? Describe(exit) : selected is null ? "Not chosen" : selected.FullName;
    public string RiotText => IsActive ? "Open. Sign in now" : justFinished ? "Login finished" : "Opens once the IP is confirmed";

    // The logo dims while connecting and each piece lights up when its step is confirmed.
    public bool OriginLit => !IsConnecting || origin is not null;
    public bool ExitLit => !IsConnecting || exit is not null;
    public bool RiotLit => !IsConnecting;
    public bool OriginBusy => IsConnecting && stage == LoginStage.CheckingOrigin;
    public bool ExitBusy => IsConnecting && (stage is LoginStage.Connecting or LoginStage.Verifying);

    static string Describe(IpInfo ip) =>
        string.Join("  ·  ", new[] { ip.Ip, ip.City, ip.Country }.Where(s => s.Length > 0));

    // --- Actions ---
    public async Task LoadAsync()
    {
        if (State is not (AppState.Loading or AppState.Ready or AppState.Unavailable)) return;
        (State, Error, NeedsWindscribe, NeedsWireGuard, NeedsRiot) = (AppState.Loading, null, false, false, false);
        Refresh();
        try
        {
            all = await vpn.ListLocationsAsync(CancellationToken.None);
            var wanted = selected?.DisplayName ?? settings.Load().LastLocation;
            selected = all.FirstOrDefault(l => l.DisplayName == wanted);
            State = AppState.Ready;
            Error = vpn.Notice;
        }
        catch (VpnException e)
        {
            (all, selected, State, NeedsWindscribe) = ([], null, AppState.Unavailable, e is WindscribeNotFoundException);
            if (!NeedsWindscribe) Error = e.Message;
        }
        if (vpn.IsLeftOn)
        {
            session.MarkVpnOn();
            (State, NeedsWindscribe, CanConfirmOff, leftOn) = (AppState.Stuck, false, true, true);
        }
        Filter();
        Refresh();
    }

    public async Task ImportAsync(IEnumerable<string> files)
    {
        if (!CanImport) return;
        var failed = new List<string>();
        VpnLocation? added = null;
        State = AppState.Loading;
        Refresh();
        foreach (var file in files)
        {
            try { added = await importer!.ImportAsync(file, CancellationToken.None); }
            catch (VpnException e) { failed.Add($"{System.IO.Path.GetFileName(file)}: {e.Message}"); }
        }
        if (added is not null) (selected, searchText) = (added, "");
        await LoadAsync();
        if (failed.Count > 0) Error = string.Join("\n", failed);
        Refresh();
    }

    public async Task RemoveSelectedAsync()
    {
        if (!CanRemove) return;
        string? problem = null;
        try
        {
            importer!.Remove(selected!);
            selected = null;
        }
        catch (VpnException e) { problem = e.Message; }
        await LoadAsync();
        if (problem is not null) Error = problem;
        Refresh();
    }

    public Task StartAsync() => CanStart ? running = RunLoginAsync(selected!) : Task.CompletedTask;

    async Task RunLoginAsync(VpnLocation location)
    {
        using var source = cancel = new CancellationTokenSource();
        NeedsWireGuard = false;
        (State, Error, NeedsRiot, origin, exit, justFinished, closeAnyway) = (AppState.Connecting, null, false, null, null, false, false);
        stage = LoginStage.CheckingOrigin;
        Refresh();
        try
        {
            exit = await session.StartAsync(location, OnProgress, source.Token);
            settings.Save(settings.Load() with { LastLocation = location.DisplayName });
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Error = e.Message;
            NeedsRiot = e is RiotNotFoundException;
            NeedsWireGuard = e is WireGuardNotFoundException;
        }
        cancel = null;
        State = StateAfterSession();
        CanConfirmOff = State == AppState.Stuck;
        if (State != AppState.Active) exit = null;
        Refresh();
    }

    AppState StateAfterSession() =>
        !session.IsActive ? AppState.Ready : session.RiotOpened ? AppState.Active : AppState.Stuck;

    void OnProgress(LoginProgress p)
    {
        stage = p.Stage;
        if (p.Stage == LoginStage.Connecting) origin = p.Ip;
        if (p.Stage == LoginStage.Launching) exit = p.Ip;
        Refresh();
    }

    public void Cancel()
    {
        cancel?.Cancel();
        Refresh();
    }

    public Task FinishAsync() => State is AppState.Active or AppState.Stuck ? running = DisconnectAsync() : Task.CompletedTask;

    async Task DisconnectAsync()
    {
        var wasStuck = State == AppState.Stuck;
        (State, Error) = (AppState.Disconnecting, null);
        Refresh();
        try
        {
            await session.FinishAsync();
            (State, exit, justFinished) = (AppState.Ready, null, !wasStuck);
            (CanConfirmOff, leftOn) = (false, false);
            if (all.Count == 0) await LoadAsync();
        }
        catch (VpnException e)
        {
            (State, Error, CanConfirmOff) = (StateAfterSession(), $"Could not disconnect the VPN. {e.Message} Try again or disconnect it in your VPN app.", true);
        }
        Refresh();
    }

    /// <summary>The way out when the CLI cannot disconnect: the user checked Windscribe.</summary>
    public void ConfirmVpnIsOff()
    {
        if (!session.IsActive || State is not (AppState.Active or AppState.Stuck)) return;
        session.MarkVpnOff();
        (State, Error, exit, CanConfirmOff, leftOn) = (AppState.Ready, null, null, false, false);
        Refresh();
    }

    public void DisconnectNow()
    {
        if (session.IsActive) session.ReleaseOnShutdown();
    }

    // --- Closing ---
    public bool MustCleanUp => !closeAnyway && (session.IsActive || IsConnecting);

    /// <summary>False if the VPN could not be disconnected; a second close is then allowed.</summary>
    public async Task<bool> CleanUpAsync()
    {
        Cancel();
        await running;
        await FinishAsync();
        if (!session.IsActive) return true;
        Error += " Closing the window again will quit anyway.";
        closeAnyway = true;
        Refresh();
        return false;
    }
}
