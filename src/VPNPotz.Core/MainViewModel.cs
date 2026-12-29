using System.ComponentModel;
using System.Globalization;

namespace VPNPotz.Core;

public enum AppState { Loading, Unavailable, Ready, Connecting, Active, Disconnecting }

public sealed class MainViewModel(IVpnClient vpn, LoginSession session, SettingsStore settings) : INotifyPropertyChanged
{
    IReadOnlyList<VpnLocation> all = [];
    VpnLocation? selected;
    string searchText = "";
    IpInfo? origin, exit;
    LoginStage stage;
    CancellationTokenSource? cancel;
    Task running = Task.CompletedTask;
    bool closeAnyway, justFinished;

    public event PropertyChangedEventHandler? PropertyChanged;
    void Refresh() => PropertyChanged?.Invoke(this, new(null));

    public AppState State { get; private set; } = AppState.Loading;
    public string? Error { get; private set; }
    public bool NeedsWindscribe { get; private set; }
    public bool NeedsRiot { get; private set; }

    // --- Ubicaciones ---
    public IReadOnlyList<VpnLocation> Locations { get; private set; } = [];

    public VpnLocation? Selected
    {
        get => selected;
        set { selected = value; justFinished = false; Refresh(); }
    }

    /// <summary>La lista borra su selección al filtrar; eso no debe borrar la elección del usuario.</summary>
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
        : $"Windscribe no ofrece «{searchText.Trim()}» en tu lista.";

    void Filter()
    {
        var query = searchText.Trim();
        var next = all.Where(l => query.Length == 0 || CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            l.DisplayName, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
        if (!next.SequenceEqual(Locations)) Locations = next;
    }

    // --- Estado para la vista ---
    public bool CanChoose => State == AppState.Ready;
    public bool CanStart => State == AppState.Ready && selected is not null;
    public bool ShowStart => State is AppState.Ready or AppState.Loading;
    public bool IsConnecting => State == AppState.Connecting;
    public bool IsCancelling => IsConnecting && cancel is { IsCancellationRequested: true };
    public bool CanCancel => IsConnecting && !IsCancelling;
    public bool IsActive => State == AppState.Active;
    public bool IsBusy => State is AppState.Loading or AppState.Connecting or AppState.Disconnecting;
    public bool CanReload => State is AppState.Ready or AppState.Unavailable;
    public bool IsUnavailable => State == AppState.Unavailable;

    public string Headline => State switch
    {
        AppState.Loading => "Buscando ciudades",
        AppState.Unavailable => NeedsWindscribe ? "Falta Windscribe" : "Windscribe no responde",
        AppState.Connecting => IsCancelling ? "Cancelando" : $"Conectando a {selected?.City}",
        AppState.Active => "Inicia sesión en Riot",
        AppState.Disconnecting => "Desconectando la VPN",
        _ when justFinished => "Listo, a jugar",
        _ => selected is null ? "Elige una ciudad" : $"Saldrás por {selected.City}",
    };

    public string Detail => State switch
    {
        AppState.Loading => "Consultando la lista de tu cuenta de Windscribe.",
        AppState.Unavailable => NeedsWindscribe
            ? "Instálalo, inicia sesión con tu cuenta gratuita y vuelve a intentarlo."
            : "Abre Windscribe, comprueba que iniciaste sesión y vuelve a intentarlo.",
        AppState.Connecting => "Riot se abrirá solo cuando la nueva IP esté confirmada.",
        AppState.Active => "Cuando hayas entrado, pulsa «Ya entré» para volver a tu conexión normal.",
        AppState.Disconnecting => "Volviendo a tu conexión normal.",
        _ when justFinished => "La VPN está desconectada. Juegas con tu conexión normal.",
        _ => selected is null ? "Tu login en Riot saldrá desde ahí." : "La VPN se usa solo para el login. Después juegas con tu conexión normal.",
    };

    public string OriginText => origin is not null ? Describe(origin) : "Se comprueba al conectar";
    public string ExitText => exit is not null ? Describe(exit) : selected is null ? "Sin elegir" : selected.FullName;
    public string RiotText => IsActive ? "Abierto. Inicia sesión" : justFinished ? "Login terminado" : "Se abre con la IP confirmada";

    // El logo se apaga al conectar y cada pieza se enciende cuando su paso está confirmado.
    public bool OriginLit => !IsConnecting || origin is not null;
    public bool ExitLit => !IsConnecting || exit is not null;
    public bool RiotLit => !IsConnecting;
    public bool OriginBusy => IsConnecting && stage == LoginStage.CheckingOrigin;
    public bool ExitBusy => IsConnecting && (stage is LoginStage.Connecting or LoginStage.Verifying);

    static string Describe(IpInfo ip) =>
        string.Join("  ·  ", new[] { ip.Ip, ip.City, ip.Country }.Where(s => s.Length > 0));

    // --- Acciones ---
    public async Task LoadAsync()
    {
        if (State is AppState.Connecting or AppState.Active or AppState.Disconnecting) return;
        (State, Error, NeedsWindscribe) = (AppState.Loading, null, false);
        Refresh();
        try
        {
            all = await vpn.ListLocationsAsync(CancellationToken.None);
            var wanted = selected?.DisplayName ?? settings.Load().LastLocation;
            selected = all.FirstOrDefault(l => l.DisplayName == wanted);
            State = AppState.Ready;
        }
        catch (VpnException e)
        {
            (all, selected, State, NeedsWindscribe) = ([], null, AppState.Unavailable, e is WindscribeNotFoundException);
            if (!NeedsWindscribe) Error = e.Message;
        }
        Filter();
        Refresh();
    }

    public Task StartAsync() => CanStart ? running = RunLoginAsync(selected!) : Task.CompletedTask;

    async Task RunLoginAsync(VpnLocation location)
    {
        using var source = cancel = new CancellationTokenSource();
        (State, Error, NeedsRiot, origin, exit, justFinished, closeAnyway) = (AppState.Connecting, null, false, null, null, false, false);
        stage = LoginStage.CheckingOrigin;
        Refresh();
        try
        {
            exit = await session.StartAsync(location, OnProgress, source.Token);
            settings.Save(settings.Load() with { LastLocation = location.DisplayName });
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is LoginException or VpnException)
        {
            Error = e.Message;
            NeedsRiot = e is RiotNotFoundException;
        }
        cancel = null;
        State = session.IsActive ? AppState.Active : AppState.Ready;
        if (!session.IsActive) exit = null;
        Refresh();
    }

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

    public Task FinishAsync() => State == AppState.Active ? running = DisconnectAsync() : Task.CompletedTask;

    async Task DisconnectAsync()
    {
        (State, Error) = (AppState.Disconnecting, null);
        Refresh();
        try
        {
            await session.FinishAsync();
            (State, exit, justFinished) = (AppState.Ready, null, true);
        }
        catch (VpnException e)
        {
            (State, Error) = (AppState.Active, $"No pude desconectar la VPN. {e.Message} Reinténtalo o desconéctala en Windscribe.");
        }
        Refresh();
    }

    // --- Cierre ---
    public bool MustCleanUp => !closeAnyway && (session.IsActive || IsConnecting);

    /// <summary>Devuelve false si la VPN no se pudo desconectar; en ese caso, un segundo cierre sí se permite.</summary>
    public async Task<bool> CleanUpAsync()
    {
        Cancel();
        await running;
        await FinishAsync();
        if (!session.IsActive) return true;
        Error += " Si vuelves a cerrar la ventana, la app se cerrará igualmente.";
        closeAnyway = true;
        Refresh();
        return false;
    }
}
