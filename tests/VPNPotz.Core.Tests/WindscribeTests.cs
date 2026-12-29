using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

public class WindscribeTests
{
    static readonly string Exe = Environment.ProcessPath!;
    static WindscribeClient Client(FakeRunner r) => new(r) { ExePath = Exe };

    [Fact] public void Parses_region_city_nickname()
    {
        var r = LocationParser.Parse("US Central - Dallas - Ranch\r\n\r\nCanada East - Toronto - The 6\n");
        Assert.Equal(2, r.Count);
        Assert.Equal(new VpnLocation("US Central - Dallas - Ranch", "Ranch"), r[0]);
        Assert.Equal(("US Central", "Dallas"), (r[0].Region, r[0].City));
    }
    [Fact] public void Line_without_separator_uses_whole_line()
    {
        var l = LocationParser.Parse("Toronto")[0];
        Assert.Equal(("Toronto", "Toronto", ""), (l.ConnectArgument, l.City, l.Region));
    }
    [Fact] public void Hyphen_inside_a_name_is_not_a_separator() =>
        Assert.Equal("Aix-en-Provence", LocationParser.Parse("France - Aix-en-Provence")[0].City);
    [Fact] public void Empty_output_returns_empty() => Assert.Empty(LocationParser.Parse(""));
    [Fact] public void Duplicate_lines_are_collapsed() => Assert.Single(LocationParser.Parse("A - B - C\nA - B - C"));

    [Fact] public async Task Connect_passes_name_as_single_argument()
    {
        var r = new FakeRunner(new(0, "", "", false));
        await Client(r).ConnectAsync(new("Canada East - Toronto - The 6", "The 6"), default);
        Assert.Equal(new[] { "connect", "The 6" }, r.LastArgs);
    }
    [Fact] public async Task Disconnect_calls_cli()
    {
        var r = new FakeRunner(new(0, "", "", false));
        await Client(r).DisconnectAsync(default);
        Assert.Equal(new[] { "disconnect" }, r.LastArgs);
    }
    [Fact] public async Task Nonzero_exit_throws_with_cli_message()
    {
        var e = await Assert.ThrowsAsync<VpnException>(() => Client(new(new(1, "Not logged in", "", false))).ConnectAsync(FakeWorld.Dallas, default));
        Assert.Contains("Not logged in", e.Message);
    }
    [Fact] public Task Timeout_throws() =>
        Assert.ThrowsAsync<VpnTimeoutException>(() => Client(new(new(0, "", "", true))).ConnectAsync(FakeWorld.Dallas, default));
    [Fact] public Task Empty_locations_throws() =>
        Assert.ThrowsAsync<VpnException>(() => Client(new(new(0, "", "", false))).ListLocationsAsync(default));
    [Fact] public Task Missing_cli_is_reported_as_not_installed() =>
        Assert.ThrowsAsync<WindscribeNotFoundException>(() => new WindscribeClient(new FakeRunner(new(0, "", "", false))) { ExePath = "/does/not/exist.exe" }.ListLocationsAsync(default));

    [Theory, InlineData("Ranch", "Ranch"), InlineData("The 6", "\"The 6\""), InlineData("", "\"\""), InlineData("a\"b", "\"a\\\"b\""), InlineData("a b\\", "\"a b\\\\\"")]
    public void Quotes_arguments(string arg, string expected) => Assert.Equal(expected, ProcessRunner.Quote(arg));

    [Fact] public async Task Timeout_kills_process()
    {
        if (OperatingSystem.IsWindows()) return;
        var r = await new ProcessRunner().RunAsync("sleep", ["30"], TimeSpan.FromMilliseconds(200), default);
        Assert.True(r.TimedOut);
    }
    [Fact] public async Task Cancel_throws_promptly()
    {
        if (OperatingSystem.IsWindows()) return;
        using var cts = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ProcessRunner().RunAsync("sleep", ["30"], TimeSpan.FromSeconds(20), cts.Token));
    }

    [Fact] public async Task Background_child_holding_the_output_is_not_a_timeout()
    {
        if (OperatingSystem.IsWindows()) return;
        var r = await new ProcessRunner().RunAsync("sh", ["-c", "echo ok; sleep 20 &"], TimeSpan.FromSeconds(10), default);
        Assert.False(r.TimedOut);
        Assert.Equal("ok", r.StdOut.Trim());
    }
}
