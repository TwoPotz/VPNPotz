using System;
using System.IO;
using System.Linq;

namespace VPNPotz.Core;

public record AppSettings(string? LastLocation = null, string? WindscribePath = null, string? RiotPath = null);

/// <summary>Plain key=value lines.</summary>
public sealed class SettingsStore(string path)
{
    public AppSettings Load()
    {
        try
        {
            var lines = File.ReadAllLines(path);
            string? Value(string key) => lines.FirstOrDefault(l => l.StartsWith(key + "=", StringComparison.Ordinal))?.Substring(key.Length + 1);
            return new(Value("location"), Value("windscribe"), Value("riot"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    /// <summary>Saving is a convenience: a full disk must not interrupt the login.</summary>
    public void Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllLines(path, new[] { ("location", s.LastLocation), ("windscribe", s.WindscribePath), ("riot", s.RiotPath) }
                .Where(p => p.Item2 is not null).Select(p => $"{p.Item1}={p.Item2}"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
