using System;
using System.IO;
using System.Linq;
using System.ComponentModel;
using System.Diagnostics;
using System.Xml;

namespace VPNPotz.Core;

public interface IRiotLauncher
{
    bool IsInstalled { get; }
    bool IsRunning { get; }
    void Launch();
}

public static class RiotClientLocator
{
    const string InstallsFile = @"C:\ProgramData\Riot Games\RiotClientInstalls.json";

    public static string? Find(string installsJson, Func<string, bool> fileExists)
    {
        try
        {
            var json = Json.Parse(installsJson);
            return new[] { json.Text("rc_live"), json.Text("rc_default") }.FirstOrDefault(p => p is not null && fileExists(p));
        }
        catch (XmlException) { return null; }
    }

    public static string? FindInstalled()
    {
        try { return Find(File.ReadAllText(InstallsFile), File.Exists); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}

public sealed class RiotLauncher : IRiotLauncher
{
    public string? ExePath { get; set; }
    public bool IsInstalled => File.Exists(ExePath);

    public bool IsRunning
    {
        get
        {
            var found = Process.GetProcessesByName("RiotClientServices");
            foreach (var p in found) p.Dispose();
            return found.Length > 0;
        }
    }

    public void Launch()
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(ExePath!) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(ExePath)! });
        }
        catch (Win32Exception e) { throw new LoginException($"Could not open Riot Client: {e.Message}"); }
    }
}
