using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VPNPotz.Core;

public sealed class WireGuardNotFoundException() : VpnException("WireGuard was not found on this PC. This location needs it.");

/// <summary>A tunnel is known to be up, so the real IP cannot be read.</summary>
public sealed class TunnelStillOnException(string reason) : VpnException($"WireGuard is still connected. {reason}");

/// <summary>What needs Windows itself.</summary>
public interface ITunnelHost
{
    /// <summary>wireguard.exe, or null if it is not installed.</summary>
    string? ExePath { get; }
    /// <summary>Whether the VPNPotz tunnel service exists.</summary>
    bool IsTunnelInstalled { get; }
    /// <summary>Runs wireguard.exe as administrator. Throws VpnException if the user declines.</summary>
    Task<int> RunElevatedAsync(string arguments);
    byte[] Protect(byte[] data);
    byte[] Unprotect(byte[] data);
}

public interface ILocationImporter
{
    Task<VpnLocation> ImportAsync(string file, CancellationToken ct);
    void Remove(VpnLocation location);
}

/// <summary>
/// Locations from WireGuard files. They are kept encrypted for this Windows user;
/// the readable copy WireGuard needs exists only while connected.
/// </summary>
public sealed class WireGuardClient(ITunnelHost host, IIpInfoClient ip, string folder) : IVpnClient, ILocationImporter
{
    const string Tunnel = "VPNPotz";
    string ActiveFile => Path.Combine(folder, Tunnel + ".conf");
    string SavedFile(string id) => Path.Combine(folder, id + ".tunnel");

    public string? Notice => null;
    public bool IsLeftOn => host.IsTunnelInstalled;

    public async Task<VpnLocation> ImportAsync(string file, CancellationToken ct)
    {
        try
        {
            if (new FileInfo(file).Length > 64 * 1024) throw new VpnException("This is not a WireGuard file.");
            var config = WireGuardConfig.Parse(File.ReadAllText(file));
            var label = Clean(config.Label.Length > 0 ? config.Label : Path.GetFileNameWithoutExtension(file));
            var location = await DescribeAsync(config, label, ct);
            Directory.CreateDirectory(folder);
            File.WriteAllLines(SavedFile(config.Id),
                [location.DisplayName, location.KnownState ?? "", Convert.ToBase64String(host.Protect(Encoding.UTF8.GetBytes(config.Text)))]);
            return location;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new VpnException("The file could not be read or saved."); }
    }

    async Task<VpnLocation> DescribeAsync(WireGuardConfig config, string label, CancellationToken ct)
    {
        try
        {
            if (IPAddress.TryParse(config.EndpointHost, out _))
            {
                var info = await ip.LookupAsync(config.EndpointHost, ct);
                if (info.City.Length > 0 && info.Country.Length > 0)
                    return new($"{Countries.Name(info.Country)} - {Clean(info.City)} - {label}", config.Id, true, info.Country == "US" ? Clean(info.Region) : null);
            }
        }
        catch (Exception e) when (e is HttpRequestException or InvalidDataException or OperationCanceledException) { ct.ThrowIfCancellationRequested(); }
        return new(label, config.Id, true);
    }

    // One line, and never the separator used in display names.
    static string Clean(string s) => string.Join(" ", s.Replace(" - ", "-").Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries));

    public void Remove(VpnLocation location)
    {
        try { File.Delete(SavedFile(location.ConnectArgument)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new VpnException("The location could not be removed."); }
    }

    public Task<IReadOnlyList<VpnLocation>> ListLocationsAsync(CancellationToken ct)
    {
        var found = new List<VpnLocation>();
        if (Directory.Exists(folder))
            foreach (var file in Directory.GetFiles(folder, "*.tunnel"))
                if (Read(file) is { } saved) found.Add(saved.Location);
        return Task.FromResult<IReadOnlyList<VpnLocation>>(found.OrderBy(l => l.DisplayName, StringComparer.OrdinalIgnoreCase).ToList());
    }

    static (VpnLocation Location, byte[] Data)? Read(string file)
    {
        try
        {
            var lines = File.ReadAllLines(file);
            return lines.Length < 3 ? null
                : (new(lines[0], Path.GetFileNameWithoutExtension(file), true, lines[1].Length > 0 ? lines[1] : null), Convert.FromBase64String(lines[2]));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) { return null; }
    }

    public async Task ConnectAsync(VpnLocation location, CancellationToken ct)
    {
        if (host.ExePath is null) throw new WireGuardNotFoundException();
        if (Read(SavedFile(location.ConnectArgument)) is not { } saved) throw new VpnException("This location could not be read. Add it again.");
        var connected = false;
        try
        {
            File.WriteAllBytes(ActiveFile, host.Unprotect(saved.Data));
            var code = await host.RunElevatedAsync($"/installtunnelservice \"{ActiveFile}\"");
            if (code != 0) throw new VpnException($"WireGuard failed with code {code}.");
            connected = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new VpnException("The tunnel file could not be written."); }
        finally { if (!connected) DeleteActiveFile(); }
        ct.ThrowIfCancellationRequested();
    }

    public async Task DisconnectAsync(CancellationToken ct)
    {
        if (host.IsTunnelInstalled)
        {
            if (host.ExePath is null) throw new TunnelStillOnException("wireguard.exe was not found.");
            int code;
            try { code = await host.RunElevatedAsync("/uninstalltunnelservice " + Tunnel); }
            catch (VpnException e) { throw new TunnelStillOnException(e.Message); }
            // Windows removes the service a moment after the command returns.
            for (var i = 0; i < 40 && host.IsTunnelInstalled; i++) await Task.Delay(250, CancellationToken.None);
            if (host.IsTunnelInstalled) throw new TunnelStillOnException($"It returned code {code}.");
        }
        DeleteActiveFile();
    }

    /// <summary>No time for a permission prompt. Without its file, the tunnel cannot come back after a restart.</summary>
    public void ReleaseOnShutdown() => DeleteActiveFile();

    void DeleteActiveFile()
    {
        try { if (Directory.Exists(folder)) File.Delete(ActiveFile); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
