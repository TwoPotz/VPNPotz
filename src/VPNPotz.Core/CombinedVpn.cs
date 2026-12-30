using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VPNPotz.Core;

/// <summary>Windscribe cities and imported WireGuard locations behind one list.</summary>
public sealed class CombinedVpn(IVpnClient windscribe, IVpnClient wireGuard) : IVpnClient
{
    IVpnClient? inUse;

    public string? Notice { get; private set; }
    public bool IsLeftOn => wireGuard.IsLeftOn;

    public async Task<IReadOnlyList<VpnLocation>> ListLocationsAsync(CancellationToken ct)
    {
        Notice = null;
        var imported = await wireGuard.ListLocationsAsync(ct);
        try { return imported.Concat(await windscribe.ListLocationsAsync(ct)).ToList(); }
        catch (VpnException e) when (imported.Count > 0)
        {
            Notice = $"Showing only your WireGuard locations. {e.Message}";
            return imported;
        }
    }

    public Task ConnectAsync(VpnLocation location, CancellationToken ct) =>
        (inUse = location.Imported ? wireGuard : windscribe).ConnectAsync(location, ct);

    public async Task DisconnectAsync(CancellationToken ct)
    {
        if (inUse != windscribe) await wireGuard.DisconnectAsync(ct);
        if (inUse != wireGuard)
            try { await windscribe.DisconnectAsync(ct); }
            catch (WindscribeNotFoundException) { } // Not installed, so not connected.
        inUse = null;
    }

    public void ReleaseOnShutdown()
    {
        if (inUse != windscribe) wireGuard.ReleaseOnShutdown();
        if (inUse != wireGuard) windscribe.ReleaseOnShutdown();
    }
}
