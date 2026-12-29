using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

sealed class FakeRunner(ProcessResult result) : IProcessRunner
{
    public string[] LastArgs = [];
    public Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct)
    {
        LastArgs = [.. args];
        return Task.FromResult(result);
    }
}

/// VPN, IP y Riot falsos que comparten un registro de llamadas.
sealed class FakeWorld : IVpnClient, IIpInfoClient, IRiotLauncher
{
    public static readonly VpnLocation Dallas = new("US Central - Dallas - Ranch", "Ranch");
    public static readonly IpInfo Home = new("198.51.100.1", "Bogota", "Bogota D.C.", "CO");
    public static readonly IpInfo Exit = new("203.0.113.5", "Dallas", "Texas", "US");

    public List<string> Log = [];
    public List<VpnLocation> Available = [Dallas, new("Canada East - Toronto - The 6", "The 6")];
    public Queue<IpInfo?> Ips = new([Home, Exit]);
    public Exception? ListError, ConnectError, DisconnectError, LaunchError;
    public TaskCompletionSource? ConnectGate, DisconnectGate;
    public bool IsInstalled { get; set; } = true;
    public bool IsRunning { get; set; }

    public Task<IReadOnlyList<VpnLocation>> ListLocationsAsync(CancellationToken ct) =>
        ListError is null ? Task.FromResult<IReadOnlyList<VpnLocation>>(Available) : throw ListError;
    public async Task ConnectAsync(VpnLocation l, CancellationToken ct)
    {
        Log.Add("connect");
        if (ConnectGate is not null) await ConnectGate.Task.WaitAsync(ct);
        if (ConnectError is not null) throw ConnectError;
    }
    public async Task DisconnectAsync(CancellationToken ct)
    {
        Log.Add("disconnect");
        if (DisconnectGate is not null) await DisconnectGate.Task;
        if (DisconnectError is not null) throw DisconnectError;
    }
    public Task<IpInfo> GetAsync(CancellationToken ct)
    {
        Log.Add("ip");
        var next = Ips.Count > 1 ? Ips.Dequeue() : Ips.Peek();
        return next is null ? throw new HttpRequestException("sin red") : Task.FromResult(next);
    }
    public void Launch()
    {
        Log.Add("launch");
        if (LaunchError is not null) throw LaunchError;
    }
    public LoginSession Session() => new(this, this, this, TimeSpan.Zero);
}
