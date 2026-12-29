using System.Text.Json;

namespace VPNPotz.Core;

public record IpInfo(string Ip, string City, string Region, string Country);

public interface IIpInfoClient { Task<IpInfo> GetAsync(CancellationToken ct); }

public sealed class IpInfoClient(HttpClient http) : IIpInfoClient
{
    /// <summary>Sin conexiones reutilizadas: una abierta antes de la VPN mostraría la IP antigua.</summary>
    public static HttpClient CreateHttpClient() =>
        new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.Zero }) { Timeout = TimeSpan.FromSeconds(8) };

    public async Task<IpInfo> GetAsync(CancellationToken ct)
    {
        using var json = JsonDocument.Parse(await http.GetStringAsync("https://ipinfo.io/json", ct));
        string Text(string name) =>
            json.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        var info = new IpInfo(Text("ip"), Text("city"), Text("region"), Text("country"));
        return info.Ip.Length > 0 ? info : throw new InvalidDataException("La respuesta no incluye la IP.");
    }
}
