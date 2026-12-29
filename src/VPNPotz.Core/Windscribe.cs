using System.ComponentModel;

namespace VPNPotz.Core;

public class VpnException(string message) : Exception(message);

public sealed class WindscribeNotFoundException() : VpnException("No encuentro Windscribe en este PC.");

/// <summary>Una ubicación tal como la lista la CLI: "Región - Ciudad - Apodo".</summary>
public record VpnLocation(string DisplayName, string ConnectArgument)
{
    string[] Parts => DisplayName.Split(LocationParser.Separator, StringSplitOptions.TrimEntries);
    public string Region => Parts is { Length: > 1 } p ? p[0] : "";
    public string City => Parts is { Length: > 1 } p ? p[1] : DisplayName;
    public string Nickname => Parts is { Length: > 2 } p ? p[^1] : "";
    public string FullName => Region.Length > 0 ? $"{City}, {Region}" : City;
    public string Subtitle => string.Join("  ·  ", new[] { Region, Nickname }.Where(s => s.Length > 0));
}

public static class LocationParser
{
    public const string Separator = " - ";

    public static IReadOnlyList<VpnLocation> Parse(string output) =>
        output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct()
            .Select(line => new VpnLocation(line, line.Split(Separator)[^1].Trim()))
            .ToList();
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
            : throw new VpnException("Windscribe no devolvió ubicaciones. Ábrelo e inicia sesión.");
    }

    public Task ConnectAsync(VpnLocation location, CancellationToken ct) => RunAsync(["connect", location.ConnectArgument], 45, ct);

    public Task DisconnectAsync(CancellationToken ct) => RunAsync(["disconnect"], 15, ct);

    async Task<string> RunAsync(string[] args, int seconds, CancellationToken ct)
    {
        if (!File.Exists(ExePath)) throw new WindscribeNotFoundException();
        ProcessResult r;
        try { r = await runner.RunAsync(ExePath, args, TimeSpan.FromSeconds(seconds), ct); }
        catch (Win32Exception e) { throw new VpnException($"No pude ejecutar Windscribe: {e.Message}"); }

        if (r.TimedOut) throw new VpnException($"Windscribe no respondió en {seconds} segundos.");
        if (r.ExitCode == 0) return r.StdOut;
        var detail = string.IsNullOrWhiteSpace(r.StdErr) ? r.StdOut.Trim() : r.StdErr.Trim();
        throw new VpnException(detail.Length > 0 ? $"Windscribe: {detail}" : $"Windscribe falló con el código {r.ExitCode}.");
    }
}
