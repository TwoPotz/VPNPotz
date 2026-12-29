using System.Text.Json;

namespace VPNPotz.Core;

public record AppSettings(string? LastLocation = null, string? WindscribePath = null, string? RiotPath = null);

public sealed class SettingsStore(string path)
{
    public AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    /// <summary>Guardar es una comodidad: un disco lleno no debe interrumpir el login.</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(settings));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
