using VPNPotz.Core;
namespace VPNPotz.Core.Tests;

public class MainViewModelTests : IDisposable
{
    readonly FakeWorld w = new();
    readonly string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
    public void Dispose() => File.Delete(path);
    MainViewModel Vm() => new(w, w.Session(), new SettingsStore(path));

    [Fact] public void Settings_round_trip()
    {
        var s = new AppSettings("US Central - Dallas - Ranch", "a", "b");
        new SettingsStore(path).Save(s);
        Assert.Equal(s, new SettingsStore(path).Load());
    }
    [Theory, InlineData(null), InlineData("{"), InlineData("null")]
    public void Corrupt_or_missing_settings_are_empty(string? content)
    {
        if (content is not null) File.WriteAllText(path, content);
        Assert.Equal(new AppSettings(), new SettingsStore(path).Load());
    }
    [Fact] public async Task Remembers_location_only_if_still_available()
    {
        var vm = Vm();
        await vm.LoadAsync();
        Assert.Null(vm.Selected);
        vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();

        var again = Vm(); await again.LoadAsync();
        Assert.Equal(FakeWorld.Dallas, again.Selected);
        w.Available.RemoveAt(0);
        var gone = Vm(); await gone.LoadAsync();
        Assert.Null(gone.Selected);
    }
    [Fact] public async Task Search_ignores_case_and_accents_and_keeps_selection()
    {
        w.Available.Add(new("Brazil - São Paulo - Samba", "Samba"));
        var vm = Vm(); await vm.LoadAsync();
        vm.Selected = FakeWorld.Dallas;
        vm.SearchText = "sao pa";
        Assert.Equal("São Paulo", Assert.Single(vm.Locations).City);
        vm.SelectedInList = null; // what the list does while filtering
        Assert.Equal(FakeWorld.Dallas, vm.Selected);
    }
    [Fact] public async Task Searching_a_city_outside_the_plan_says_so()
    {
        var vm = Vm(); await vm.LoadAsync();
        vm.SearchText = "Boston";
        Assert.Empty(vm.Locations);
        Assert.Contains("Boston", vm.EmptyText);
        vm.SearchText = "";
        Assert.Null(vm.EmptyText);
    }
    [Theory, InlineData("texas"), InlineData("Dallas, Texas"), InlineData("united states dallas")]
    public async Task Search_finds_a_city_by_state_or_country(string query)
    {
        var vm = Vm(); await vm.LoadAsync();
        vm.SearchText = query;
        Assert.Equal(FakeWorld.Dallas, Assert.Single(vm.Locations));
    }
    [Fact] public async Task Vpn_left_on_by_a_previous_run_asks_to_disconnect_first()
    {
        w.IsLeftOn = true;
        var vm = Vm(); await vm.LoadAsync();
        Assert.Equal(AppState.Stuck, vm.State);
        Assert.Contains("previous", vm.Detail);
        await vm.FinishAsync();
        Assert.Equal(AppState.Ready, vm.State);
        Assert.NotEmpty(vm.Locations);
    }
    [Fact] public async Task Import_reports_bad_files_and_selects_the_new_location()
    {
        var added = new VpnLocation("United States - Boston - US-FREE#7", "id", Imported: true);
        var importer = new FakeImporter(added, w);
        var vm = new MainViewModel(w, w.Session(), new SettingsStore(path), importer);
        await vm.LoadAsync();
        await vm.ImportAsync(["good.conf", "bad.conf"]);
        Assert.Equal(added, vm.Selected);
        Assert.Contains("bad.conf", vm.Error);
        Assert.True(vm.CanRemove);
        await vm.RemoveSelectedAsync();
        Assert.DoesNotContain(added, vm.Locations);
        Assert.Null(vm.Selected);
    }
    sealed class FakeImporter(VpnLocation added, FakeWorld w) : ILocationImporter
    {
        public Task<VpnLocation> ImportAsync(string file, CancellationToken ct)
        {
            if (file == "bad.conf") throw new VpnException("Not a WireGuard file.");
            w.Available.Add(added);
            return Task.FromResult(added);
        }
        public void Remove(VpnLocation l) => w.Available.Remove(l);
    }
    [Fact] public async Task Full_flow_moves_through_states()
    {
        w.ConnectGate = new();
        var vm = Vm(); await vm.LoadAsync();
        Assert.False(vm.CanStart);
        vm.Selected = FakeWorld.Dallas;
        Assert.True(vm.CanStart);
        var t = vm.StartAsync();
        Assert.Equal(AppState.Connecting, vm.State);
        w.ConnectGate.SetResult(); await t;
        Assert.Equal(AppState.Active, vm.State);
        Assert.Contains("203.0.113.5", vm.ExitText);
        await vm.FinishAsync();
        Assert.Equal(AppState.Ready, vm.State);
        Assert.Null(vm.Error);
    }
    [Fact] public async Task Cancel_returns_to_ready_without_error()
    {
        w.ConnectGate = new();
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        var t = vm.StartAsync(); vm.Cancel(); await t;
        Assert.Equal(AppState.Ready, vm.State);
        Assert.Null(vm.Error);
    }
    [Fact] public async Task Failure_shows_error_and_allows_retry()
    {
        w.ConnectError = new VpnException("Data limit");
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();
        Assert.Contains("Data limit", vm.Error);
        Assert.True(vm.CanStart);
    }
    [Fact] public async Task Missing_windscribe_asks_for_setup()
    {
        w.ListError = new WindscribeNotFoundException();
        var vm = Vm(); await vm.LoadAsync();
        Assert.Equal(AppState.Unavailable, vm.State);
        Assert.True(vm.NeedsWindscribe);
    }
    [Fact] public async Task Missing_riot_offers_to_locate_it()
    {
        w.IsInstalled = false;
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();
        Assert.True(vm.NeedsRiot);
    }
    [Fact] public async Task Close_cancels_a_pending_connection_and_disconnects()
    {
        w.ConnectGate = new();
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        _ = vm.StartAsync();
        Assert.True(vm.MustCleanUp);
        Assert.True(await vm.CleanUpAsync());
        Assert.Equal("disconnect", w.Log.Last());
        Assert.False(vm.MustCleanUp);
    }
    [Fact] public async Task Failed_close_reports_and_second_close_is_allowed()
    {
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();
        w.DisconnectError = new VpnException("x");
        Assert.False(await vm.CleanUpAsync());
        Assert.NotNull(vm.Error);
        Assert.False(vm.MustCleanUp);
    }
    [Fact] public async Task Close_during_disconnect_waits_for_it()
    {
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();
        w.DisconnectGate = new();
        _ = vm.FinishAsync();
        var close = vm.CleanUpAsync();
        Assert.False(close.IsCompleted);
        w.DisconnectGate.SetResult();
        Assert.True(await close);
        Assert.Null(vm.Error);
    }

    [Fact] public async Task Failed_cleanup_never_claims_riot_is_open_and_can_be_dismissed()
    {
        w.ConnectError = w.DisconnectError = new VpnException("x");
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();
        Assert.Equal(AppState.Stuck, vm.State);
        await vm.FinishAsync(); // retry still fails
        Assert.Equal(AppState.Stuck, vm.State);
        vm.ConfirmVpnIsOff();
        Assert.Equal(AppState.Ready, vm.State);
        Assert.False(vm.MustCleanUp);
    }
    [Fact] public async Task Unexpected_error_is_shown_instead_of_hanging()
    {
        w.LaunchError = new IOException("boom");
        var vm = Vm(); await vm.LoadAsync(); vm.Selected = FakeWorld.Dallas;
        await vm.StartAsync();
        Assert.Equal(AppState.Ready, vm.State);
        Assert.Contains("boom", vm.Error);
    }
}
