using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace VPNPotz.Core;

public class LoginException(string message) : Exception(message);

public sealed class RiotNotFoundException() : LoginException("Riot Client was not found on this PC.");

public enum LoginStage { CheckingOrigin, Connecting, Verifying, Launching }

public record LoginProgress(LoginStage Stage, IpInfo? Ip = null);

/// <summary>Connects, checks that the IP changed and only then opens Riot. Disconnects if anything fails.</summary>
public sealed class LoginSession(IVpnClient vpn, IIpInfoClient ip, IRiotLauncher riot, TimeSpan ipRetryDelay)
{
    const int IpAttempts = 5;

    /// <summary>This app has connected the VPN, or may have.</summary>
    public bool IsActive { get; private set; }

    public bool RiotOpened { get; private set; }

    public async Task<IpInfo> StartAsync(VpnLocation location, Action<LoginProgress>? progress, CancellationToken ct)
    {
        if (!riot.IsInstalled) throw new RiotNotFoundException();
        RequireRiotClosed();

        progress?.Invoke(new(LoginStage.CheckingOrigin));
        // A VPN that is already up would hide the real IP. The CLI may fail if none was, but no answer means we cannot tell.
        try { await vpn.DisconnectAsync(ct); }
        catch (VpnException e) when (e is not (WindscribeNotFoundException or VpnTimeoutException or TunnelStillOnException)) { }

        IpInfo origin;
        try { origin = await ip.GetAsync(ct); }
        catch (Exception e) when (IsIpFailure(e, ct)) { throw new LoginException("Could not check your IP. Check your internet connection."); }

        IsActive = true;
        try
        {
            progress?.Invoke(new(LoginStage.Connecting, origin));
            await vpn.ConnectAsync(location, ct);
            progress?.Invoke(new(LoginStage.Verifying));
            var exit = await WaitForNewIpAsync(origin, ct);
            progress?.Invoke(new(LoginStage.Launching, exit));
            ct.ThrowIfCancellationRequested();
            RequireRiotClosed();
            riot.Launch();
            RiotOpened = true;
            return exit;
        }
        catch (Exception e)
        {
            try { await FinishAsync(); }
            catch (VpnException)
            {
                var cause = e is OperationCanceledException ? "Connection cancelled." : e.Message;
                throw new LoginException($"{cause} The VPN may still be connected: check your VPN app.");
            }
            throw;
        }
    }

    public async Task FinishAsync()
    {
        await vpn.DisconnectAsync(CancellationToken.None);
        MarkVpnOff();
    }

    /// <summary>A previous run left the VPN on.</summary>
    public void MarkVpnOn() => IsActive = true;

    public void ReleaseOnShutdown() => vpn.ReleaseOnShutdown();

    /// <summary>For when the user has checked and disconnecting keeps failing.</summary>
    public void MarkVpnOff() => IsActive = RiotOpened = false;

    void RequireRiotClosed()
    {
        // An open client may already hold a session on the normal IP.
        if (riot.IsRunning)
            throw new LoginException("Riot Client is already open. Quit it from the system tray too, then try again.");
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
        throw new LoginException("Your IP did not change, so Riot was not opened.");
    }

    static bool IsIpFailure(Exception e, CancellationToken ct) =>
        e is HttpRequestException or InvalidDataException || (e is OperationCanceledException && !ct.IsCancellationRequested);
}
