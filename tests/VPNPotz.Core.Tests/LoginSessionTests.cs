using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

public class LoginSessionTests
{
    readonly FakeWorld w = new();

    [Fact] public async Task Start_runs_in_safe_order()
    {
        var s = w.Session();
        Assert.Equal(FakeWorld.Exit, await s.StartAsync(FakeWorld.Dallas, null, default));
        Assert.Equal(["disconnect", "ip", "connect", "ip", "launch"], w.Log);
        Assert.True(s.IsActive);
    }
    [Fact] public async Task Initial_disconnect_error_is_tolerated()
    {
        w.DisconnectError = new VpnException("already disconnected");
        var s = w.Session();
        await s.StartAsync(FakeWorld.Dallas, null, default);
        Assert.True(s.IsActive);
    }
    [Fact] public async Task Ip_check_retries_until_it_changes()
    {
        w.Ips = new([FakeWorld.Home, null, FakeWorld.Home, FakeWorld.Exit]);
        Assert.Equal(FakeWorld.Exit, await w.Session().StartAsync(FakeWorld.Dallas, null, default));
    }
    async Task FailsClean<T>() where T : Exception
    {
        var s = w.Session();
        await Assert.ThrowsAsync<T>(() => s.StartAsync(FakeWorld.Dallas, null, default));
        Assert.Equal("disconnect", w.Log.Last());
        Assert.False(s.IsActive);
    }
    [Fact] public async Task Same_ip_never_launches()
    {
        w.Ips = new([FakeWorld.Home]);
        await FailsClean<LoginException>();
        Assert.DoesNotContain("launch", w.Log);
    }
    [Fact] public Task Connect_failure_disconnects() { w.ConnectError = new VpnException("x"); return FailsClean<VpnException>(); }
    [Fact] public Task Launch_failure_disconnects() { w.LaunchError = new LoginException("x"); return FailsClean<LoginException>(); }
    [Fact] public async Task Original_ip_failure_never_connects()
    {
        w.Ips = new([null]);
        await Assert.ThrowsAsync<LoginException>(() => w.Session().StartAsync(FakeWorld.Dallas, null, default));
        Assert.DoesNotContain("connect", w.Log);
    }
    [Fact] public async Task Cancel_disconnects()
    {
        w.ConnectGate = new();
        using var cts = new CancellationTokenSource();
        var s = w.Session();
        var t = s.StartAsync(FakeWorld.Dallas, null, cts.Token);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t);
        Assert.Equal("disconnect", w.Log.Last());
    }
    [Fact] public async Task Failed_cleanup_stays_active_and_says_so()
    {
        w.ConnectError = new VpnException("broken"); w.DisconnectError = new VpnException("no");
        var s = w.Session();
        var e = await Assert.ThrowsAsync<LoginException>(() => s.StartAsync(FakeWorld.Dallas, null, default));
        Assert.Contains("broken", e.Message);
        Assert.True(s.IsActive);
    }
    [Theory, InlineData(true, true), InlineData(false, false)]
    public async Task Riot_running_or_missing_never_touches_vpn(bool installed, bool running)
    {
        w.IsInstalled = installed; w.IsRunning = running;
        await Assert.ThrowsAnyAsync<LoginException>(() => w.Session().StartAsync(FakeWorld.Dallas, null, default));
        Assert.Empty(w.Log);
    }
    [Fact] public async Task Finish_disconnects_and_clears_active()
    {
        var s = w.Session();
        await s.StartAsync(FakeWorld.Dallas, null, default);
        await s.FinishAsync();
        Assert.Equal("disconnect", w.Log.Last());
        Assert.False(s.IsActive);
    }
    [Fact] public async Task Finish_failure_keeps_active()
    {
        var s = w.Session();
        await s.StartAsync(FakeWorld.Dallas, null, default);
        w.DisconnectError = new VpnException("x");
        await Assert.ThrowsAsync<VpnException>(s.FinishAsync);
        Assert.True(s.IsActive);
    }

    [Fact] public async Task Initial_disconnect_timeout_stops_because_the_real_ip_is_unknown()
    {
        w.DisconnectError = new VpnTimeoutException(15);
        await Assert.ThrowsAsync<VpnTimeoutException>(() => w.Session().StartAsync(FakeWorld.Dallas, null, default));
        Assert.DoesNotContain("connect", w.Log);
    }
    [Fact] public async Task Cancel_during_the_last_ip_check_never_launches()
    {
        using var cts = new CancellationTokenSource();
        w.OnCall = c => { if (c == "ip" && w.Log.Contains("connect")) cts.Cancel(); };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => w.Session().StartAsync(FakeWorld.Dallas, null, cts.Token));
        Assert.DoesNotContain("launch", w.Log);
    }
    [Fact] public async Task Riot_opened_while_connecting_is_rejected()
    {
        w.OnCall = c => w.IsRunning |= c == "connect";
        await FailsClean<LoginException>();
        Assert.DoesNotContain("launch", w.Log);
    }
}
