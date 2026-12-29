using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VPNPotz.Core;

public class VpnException(string message) : Exception(message);

public sealed class VpnTimeoutException(int seconds) : VpnException($"Windscribe did not respond within {seconds} seconds.");

public sealed class WindscribeNotFoundException() : VpnException("Windscribe was not found on this PC.");

/// <summary>A location as the CLI lists it: "Region - City - Nickname".</summary>
public record VpnLocation(string DisplayName, string ConnectArgument)
{
    string[] Parts => LocationParser.Split(DisplayName);
    public string Region => Parts.Length > 1 ? Parts[0] : "";
    public string City => Parts.Length > 1 ? Parts[1] : DisplayName;
    public string Nickname => Parts.Length > 2 ? Parts.Last() : "";
    public string FullName => Region.Length > 0 ? $"{City}, {Region}" : City;
    public string Subtitle => string.Join("  ·  ", new[] { Region, Nickname }.Where(s => s.Length > 0));
}

public static class LocationParser
{
    public static string[] Split(string line) =>
        line.Split([" - "], StringSplitOptions.None).Select(p => p.Trim()).ToArray();

    public static IReadOnlyList<VpnLocation> Parse(string output) =>
        output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Distinct()
            .Select(l => new VpnLocation(l, Split(l).Last())).ToList();
}

public interface IVpnClient
{
    Task<IReadOnlyList<VpnLocation>> ListLocationsAsync(CancellationToken ct);
    Task ConnectAsync(VpnLocation location, CancellationToken ct);
    Task DisconnectAsync(CancellationToken ct);
}

public sealed class WindscribeClient(IProcessRunner runner) : IVpnClient
{
    public string ExePath { get; set; } = @"C:\Program Files\Windscribe\windscribe-cli.exe";

    public async Task<IReadOnlyList<VpnLocation>> ListLocationsAsync(CancellationToken ct)
    {
        var locations = LocationParser.Parse(await RunAsync(["locations"], 15, ct));
        return locations.Count > 0 ? locations
            : throw new VpnException("Windscribe returned no locations. Open it and sign in.");
    }

    public Task ConnectAsync(VpnLocation location, CancellationToken ct) => RunAsync(["connect", location.ConnectArgument], 45, ct);

    public Task DisconnectAsync(CancellationToken ct) => RunAsync(["disconnect"], 15, ct);

    async Task<string> RunAsync(string[] args, int seconds, CancellationToken ct)
    {
        if (!File.Exists(ExePath)) throw new WindscribeNotFoundException();
        ProcessResult r;
        try { r = await runner.RunAsync(ExePath, args, TimeSpan.FromSeconds(seconds), ct); }
        catch (Win32Exception e) { throw new VpnException($"Could not run Windscribe: {e.Message}"); }

        if (r.TimedOut) throw new VpnTimeoutException(seconds);
        if (r.ExitCode == 0) return r.StdOut;
        var detail = string.IsNullOrWhiteSpace(r.StdErr) ? r.StdOut.Trim() : r.StdErr.Trim();
        throw new VpnException(detail.Length > 0 ? $"Windscribe: {detail}" : $"Windscribe failed with code {r.ExitCode}.");
    }
}
