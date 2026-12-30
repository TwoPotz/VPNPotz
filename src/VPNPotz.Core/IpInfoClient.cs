using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace VPNPotz.Core;

public record IpInfo(string Ip, string City, string Region, string Country);

public interface IIpInfoClient 
{
    Task<IpInfo> GetAsync(CancellationToken ct);
    /// <summary>Where another IP is.</summary>
    Task<IpInfo> LookupAsync(string ip, CancellationToken ct);
}

public sealed class IpInfoClient(HttpClient http) : IIpInfoClient
{
    /// <summary>No connection reuse: one opened before the VPN would report the old IP.</summary>
    public static HttpClient CreateHttpClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        http.DefaultRequestHeaders.ConnectionClose = true;
        return http;
    }

    public Task<IpInfo> GetAsync(CancellationToken ct) => ReadAsync("https://ipinfo.io/json", ct);

    public Task<IpInfo> LookupAsync(string ip, CancellationToken ct) => ReadAsync($"https://ipinfo.io/{Uri.EscapeDataString(ip)}/json", ct);

    async Task<IpInfo> ReadAsync(string url, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        try
        {
            var json = Json.Parse(await response.Content.ReadAsStringAsync());
            var ip = json.Text("ip") ?? throw new InvalidDataException("The response has no IP.");
            return new(ip, json.Text("city") ?? "", json.Text("region") ?? "", json.Text("country") ?? "");
        }
        catch (XmlException e) { throw new InvalidDataException("The response is not JSON.", e); }
    }
}
