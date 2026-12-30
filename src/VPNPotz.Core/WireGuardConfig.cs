using System;
using System.Collections.Generic;
using System.Linq;

namespace VPNPotz.Core;

/// <summary>A checked WireGuard file. Text is rebuilt from known fields only, so nothing else reaches WireGuard.</summary>
public record WireGuardConfig(string Text, string Label, string EndpointHost, string Id)
{
    static readonly string[] InterfaceKeys = ["PrivateKey", "Address", "DNS", "MTU", "ListenPort"];
    static readonly string[] PeerKeys = ["PublicKey", "PresharedKey", "AllowedIPs", "Endpoint", "PersistentKeepalive"];
    static readonly string[] ScriptKeys = ["PreUp", "PostUp", "PreDown", "PostDown"];

    /// <exception cref="VpnException">Never includes a key in its message.</exception>
    public static WireGuardConfig Parse(string text)
    {
        var fields = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string section = "", label = "";
        var peers = 0;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("#", StringComparison.Ordinal))
            {
                if (section == "peer" && label.Length == 0) label = line.TrimStart('#').Trim();
                continue;
            }
            line = line.Split('#')[0].Trim();
            if (line.Length == 0) continue;
            if (line[0] == '[')
            {
                section = line.Trim('[', ']').ToLowerInvariant();
                if (section == "peer" && ++peers > 1) throw new VpnException("Only files with one peer are supported.");
                continue;
            }
            var equals = line.IndexOf('=');
            if (equals < 1) throw new VpnException("This is not a WireGuard file.");
            var key = line.Substring(0, equals).Trim();
            if (ScriptKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                throw new VpnException("This file runs commands on your PC, so it was not added.");
            var known = (section == "interface" ? InterfaceKeys : section == "peer" ? PeerKeys : [])
                .FirstOrDefault(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (known is null) continue;
            if (!fields.TryGetValue(known, out var values)) fields[known] = values = [];
            values.Add(line.Substring(equals + 1).Trim());
        }

        string Get(string key) => fields.TryGetValue(key, out var v) ? string.Join(", ", v) : "";
        if (fields.Count == 0) throw new VpnException("This is not a WireGuard file.");
        foreach (var key in new[] { "PrivateKey", "Address", "PublicKey", "AllowedIPs", "Endpoint" })
            if (Get(key).Length == 0) throw new VpnException($"The file has no {key}.");
        foreach (var key in new[] { "PrivateKey", "PublicKey", "PresharedKey" })
            if (Get(key).Length > 0 && !IsKey(Get(key))) throw new VpnException($"The {key} is not valid.");
        if (!Get("AllowedIPs").Split(',').Any(a => a.Trim() == "0.0.0.0/0"))
            throw new VpnException("This tunnel does not carry all traffic, so Riot could see your real IP.");

        var endpoint = Get("Endpoint");
        var colon = endpoint.LastIndexOf(':');
        if (colon < 1) throw new VpnException("The Endpoint is not valid.");

        string Section(string name, string[] keys) =>
            $"[{name}]\r\n" + string.Concat(keys.Where(k => Get(k).Length > 0).Select(k => $"{k} = {Get(k)}\r\n"));
        return new(Section("Interface", InterfaceKeys) + "\r\n" + Section("Peer", PeerKeys), label,
            endpoint.Substring(0, colon).Trim('[', ']'), Hash(Get("PublicKey") + endpoint + Get("Address")));
    }

    static bool IsKey(string value)
    {
        try { return Convert.FromBase64String(value).Length == 32; }
        catch (FormatException) { return false; }
    }

    static string Hash(string value)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value)), 0, 8).Replace("-", "").ToLowerInvariant();
    }
}
