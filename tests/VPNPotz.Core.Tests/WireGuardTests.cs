using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

public sealed class WireGuardTests : IDisposable
{
    static readonly string Key = Convert.ToBase64String(Enumerable.Range(0, 32).Select(i => (byte)i).ToArray());
    static readonly string Conf = $"""
        [Interface]
        # Key for test
        PrivateKey = {Key}
        Address = 10.2.0.2/32
        DNS = 10.2.0.1

        [Peer]
        # US-FREE#12
        PublicKey = {Key}
        AllowedIPs = 0.0.0.0/0, ::/0
        Endpoint = 203.0.113.9:51820
        """;

    sealed class Host : ITunnelHost
    {
        public string? ExePath { get; set; } = "wireguard.exe";
        public bool IsTunnelInstalled { get; set; }
        public List<string> Runs = [];
        public string? ConfAtInstall;
        public int ExitCode;
        public bool Declined;
        public Task<int> RunElevatedAsync(string arguments)
        {
            Runs.Add(arguments);
            if (Declined) throw new VpnException("Permission was declined.");
            if (ExitCode == 0) IsTunnelInstalled = arguments.StartsWith("/install");
            if (arguments.StartsWith("/install")) ConfAtInstall = File.ReadAllText(arguments.Split('"')[1]);
            return Task.FromResult(ExitCode);
        }
        public byte[] Protect(byte[] d) => d.Select(b => (byte)(b ^ 0x5A)).ToArray();
        public byte[] Unprotect(byte[] d) => Protect(d);
    }

    readonly string dir = Directory.CreateTempSubdirectory("vpnpotz").FullName;
    readonly Host host = new();
    readonly FakeWorld w = new();
    public void Dispose() => Directory.Delete(dir, true);
    WireGuardClient Client() => new(host, w, Path.Combine(dir, "tunnels"));
    string Write(string text, string name = "wg-US-FREE-12.conf") { var p = Path.Combine(dir, name); File.WriteAllText(p, text); return p; }
    string ActiveConf => Path.Combine(dir, "tunnels", "VPNPotz.conf");

    [Fact] public void Parses_a_proton_file()
    {
        var c = WireGuardConfig.Parse(Conf);
        Assert.Equal(("US-FREE#12", "203.0.113.9"), (c.Label, c.EndpointHost));
        Assert.Contains($"PrivateKey = {Key}", c.Text);
    }
    [Theory, InlineData("PostUp"), InlineData("predown"), InlineData("PreUp"), InlineData("PostDown")]
    public void Rejects_scripts(string key) =>
        Assert.Contains("commands", Assert.Throws<VpnException>(() => WireGuardConfig.Parse(Conf.Replace("DNS =", key + " = calc.exe\nDNS ="))).Message);
    [Theory, InlineData("PrivateKey"), InlineData("PublicKey"), InlineData("Endpoint"), InlineData("AllowedIPs"), InlineData("Address")]
    public void Rejects_missing_fields_without_echoing_keys(string field)
    {
        var e = Assert.Throws<VpnException>(() => WireGuardConfig.Parse(string.Join("\n", Conf.Split('\n').Where(l => !l.StartsWith(field)))));
        Assert.DoesNotContain(Key, e.Message);
    }
    [Fact] public void Rejects_a_tunnel_that_does_not_carry_all_traffic() =>
        Assert.Throws<VpnException>(() => WireGuardConfig.Parse(Conf.Replace("0.0.0.0/0, ::/0", "10.0.0.0/8")));
    [Theory, InlineData(""), InlineData("hello"), InlineData("[Peer]\nPublicKey = nope")]
    public void Rejects_other_files(string text) => Assert.Throws<VpnException>(() => WireGuardConfig.Parse(text));

    [Fact] public async Task Import_names_the_city_and_encrypts_the_key()
    {
        w.Geo["203.0.113.9"] = new("203.0.113.9", "Boston", "Massachusetts", "US");
        var l = await Client().ImportAsync(Write(Conf), default);
        Assert.Equal(("Boston", "Massachusetts", "United States", "US-FREE#12", true), (l.City, l.State, l.Region, l.Nickname, l.Imported));
        Assert.Equal(l, Assert.Single(await Client().ListLocationsAsync(default)));
        foreach (var f in Directory.GetFiles(Path.Combine(dir, "tunnels"))) Assert.DoesNotContain(Key, File.ReadAllText(f));
    }
    [Fact] public async Task Import_works_offline_and_same_file_is_not_duplicated()
    {
        var file = Write(Conf.Replace("# US-FREE#12", ""));
        await Client().ImportAsync(file, default);
        var l = await Client().ImportAsync(file, default);
        Assert.Equal("wg-US-FREE-12", l.City);
        Assert.Single(await Client().ListLocationsAsync(default));
        Client().Remove(l);
        Assert.Empty(await Client().ListLocationsAsync(default));
    }
    [Fact] public async Task Damaged_saved_files_are_skipped()
    {
        await Client().ImportAsync(Write(Conf), default);
        File.WriteAllText(Path.Combine(dir, "tunnels", "x.tunnel"), "junk");
        Assert.Single(await Client().ListLocationsAsync(default));
    }
    [Fact] public async Task Connect_and_disconnect_leave_no_plain_key_behind()
    {
        var c = Client(); var l = await c.ImportAsync(Write(Conf), default);
        await c.ConnectAsync(l, default);
        Assert.Contains(Key, host.ConfAtInstall);
        Assert.True(c.IsLeftOn);
        await c.DisconnectAsync(default);
        Assert.Equal("/uninstalltunnelservice VPNPotz", host.Runs.Last());
        Assert.False(File.Exists(ActiveConf));
    }
    [Fact] public async Task Disconnect_without_a_tunnel_never_asks_for_permission()
    {
        await Client().DisconnectAsync(default);
        Assert.Empty(host.Runs);
    }
    [Theory, InlineData(true, 0), InlineData(false, 5)]
    public async Task Declined_or_failed_connect_removes_the_plain_file(bool declined, int exit)
    {
        var c = Client(); var l = await c.ImportAsync(Write(Conf), default);
        (host.Declined, host.ExitCode) = (declined, exit);
        await Assert.ThrowsAsync<VpnException>(() => c.ConnectAsync(l, default));
        Assert.False(File.Exists(ActiveConf));
    }
    [Fact] public async Task Missing_wireguard_is_reported()
    {
        var c = Client(); var l = await c.ImportAsync(Write(Conf), default);
        host.ExePath = null;
        await Assert.ThrowsAsync<WireGuardNotFoundException>(() => c.ConnectAsync(l, default));
    }

    // --- Both providers together ---
    [Fact] public async Task Imported_locations_work_without_windscribe()
    {
        var c = Client(); var l = await c.ImportAsync(Write(Conf), default);
        w.ListError = new WindscribeNotFoundException();
        var both = new CombinedVpn(w, c);
        Assert.Equal(l, Assert.Single(await both.ListLocationsAsync(default)));
        Assert.NotNull(both.Notice);
        w.DisconnectError = new WindscribeNotFoundException();
        await both.DisconnectAsync(default); // tolerated: nothing to disconnect
        await both.ConnectAsync(l, default);
        Assert.DoesNotContain("connect", w.Log);
        Assert.True(host.IsTunnelInstalled);
    }
    [Fact] public async Task Without_any_location_the_windscribe_error_is_shown()
    {
        w.ListError = new WindscribeNotFoundException();
        await Assert.ThrowsAsync<WindscribeNotFoundException>(() => new CombinedVpn(w, Client()).ListLocationsAsync(default));
    }
    [Fact] public async Task Before_connecting_both_are_turned_off_and_after_only_the_one_in_use()
    {
        var both = new CombinedVpn(w, Client());
        host.IsTunnelInstalled = true;
        await both.DisconnectAsync(default);
        Assert.Equal(["disconnect"], w.Log);
        Assert.False(host.IsTunnelInstalled);

        var l = await Client().ImportAsync(Write(Conf), default);
        await both.ConnectAsync(l, default);
        await both.DisconnectAsync(default);
        Assert.Equal(["disconnect"], w.Log);
        Assert.False(host.IsTunnelInstalled);
    }
    [Fact] public async Task Shutdown_never_asks_for_permission_and_drops_the_plain_file()
    {
        var c = Client(); var both = new CombinedVpn(w, c);
        await both.ConnectAsync(await c.ImportAsync(Write(Conf), default), default);
        var before = host.Runs.Count;
        both.ReleaseOnShutdown();
        Assert.Equal(before, host.Runs.Count);
        Assert.False(File.Exists(ActiveConf));
    }
}
