using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Win32;
using VPNPotz.Core;

namespace VPNPotz.App;

sealed class WindowsTunnelHost : ITunnelHost
{
    const int DeclinedByUser = 1223;

    static readonly string Exe = Path.Combine(
        Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", "WireGuard", "wireguard.exe");

    public string? ExePath => File.Exists(Exe) ? Exe : null;

    public bool IsTunnelInstalled
    {
        get
        {
            using var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WireGuardTunnel$VPNPotz");
            return service is not null;
        }
    }

    // Off the UI thread: starting the process blocks until the permission prompt is answered.
    public Task<int> RunElevatedAsync(string arguments) => Task.Run(() =>
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Exe, arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            })!;
            return process.WaitForExit(30_000) ? process.ExitCode : throw new VpnException("WireGuard did not respond within 30 seconds.");
        }
        catch (Win32Exception e)
        {
            throw new VpnException(e.NativeErrorCode == DeclinedByUser ? "Administrator permission was declined." : $"Could not run WireGuard: {e.Message}");
        }
    });

    public byte[] Protect(byte[] data) => ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);

    public byte[] Unprotect(byte[] data)
    {
        try { return ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser); }
        catch (CryptographicException) { throw new VpnException("This location was saved by another Windows user. Add it again."); }
    }
}
