using System.Text.Json;

namespace VPNPotz.Core;

public class LoginException(string message) : Exception(message);

public sealed class RiotNotFoundException() : LoginException("No encuentro Riot Client en este PC.");

public enum LoginStage { CheckingOrigin, Connecting, Verifying, Launching }

public record LoginProgress(LoginStage Stage, IpInfo? Ip = null);

/// <summary>Conecta, comprueba que la IP cambió y solo entonces abre Riot. Si algo falla, desconecta.</summary>
public sealed class LoginSession(IVpnClient vpn, IIpInfoClient ip, IRiotLauncher riot, TimeSpan ipRetryDelay)
{
    const int IpAttempts = 5;

    /// <summary>La VPN está, o podría estar, conectada por esta app.</summary>
    public bool IsActive { get; private set; }

    public async Task<IpInfo> StartAsync(VpnLocation location, Action<LoginProgress>? progress, CancellationToken ct)
    {
        if (!riot.IsInstalled) throw new RiotNotFoundException();
        if (riot.IsRunning)
            throw new LoginException("Riot Client ya está abierto. Ciérralo también en la bandeja del sistema y vuelve a intentarlo.");

        progress?.Invoke(new(LoginStage.CheckingOrigin));
        // Una VPN ya conectada falsearía la IP de origen. La CLI puede fallar si no había ninguna: no importa.
        try { await vpn.DisconnectAsync(ct); }
        catch (VpnException e) when (e is not WindscribeNotFoundException) { }

        IpInfo origin;
        try { origin = await ip.GetAsync(ct); }
        catch (Exception e) when (IsIpFailure(e, ct)) { throw new LoginException("No pude comprobar tu IP. Revisa tu conexión a internet."); }

        IsActive = true;
        try
        {
            progress?.Invoke(new(LoginStage.Connecting, origin));
            await vpn.ConnectAsync(location, ct);
            progress?.Invoke(new(LoginStage.Verifying));
            var exit = await WaitForNewIpAsync(origin, ct);
            progress?.Invoke(new(LoginStage.Launching, exit));
            riot.Launch();
            return exit;
        }
        catch (Exception e)
        {
            try { await FinishAsync(); }
            catch (VpnException)
            {
                var cause = e is OperationCanceledException ? "Conexión cancelada." : e.Message;
                throw new LoginException($"{cause} Tampoco pude confirmar que la VPN se desconectó: revísalo en Windscribe.");
            }
            throw;
        }
    }

    public async Task FinishAsync()
    {
        await vpn.DisconnectAsync(CancellationToken.None);
        IsActive = false;
    }

    async Task<IpInfo> WaitForNewIpAsync(IpInfo origin, CancellationToken ct)
    {
        for (var i = 0; i < IpAttempts; i++)
        {
            if (i > 0) await Task.Delay(ipRetryDelay, ct);
            try
            {
                var now = await ip.GetAsync(ct);
                if (now.Ip != origin.Ip) return now;
            }
            catch (Exception e) when (IsIpFailure(e, ct)) { }
        }
        throw new LoginException("No pude confirmar que tu IP cambió, así que no abrí Riot.");
    }

    static bool IsIpFailure(Exception e, CancellationToken ct) =>
        e is HttpRequestException or InvalidDataException or JsonException || (e is OperationCanceledException && !ct.IsCancellationRequested);
}
