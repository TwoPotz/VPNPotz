using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using VPNPotz.Core;

namespace VPNPotz.App;

public sealed class MainForm : Form
{
    const float Dim = 0.14f;

    readonly MainViewModel vm;
    readonly float scale;
    readonly Panel side, searchBox;
    readonly TextBox search;
    readonly Label placeholder, empty, headline, detail, error;
    readonly CityList cities;
    readonly LogoView logo;
    readonly Label[] stepNames, stepValues;
    readonly RoundButton reload, start, cancel, finish, retry, download, pickWindscribe, pickRiot, confirmOff, add, remove, getWireGuard;
    readonly RoundButton[] actions;
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 80 }; // runs only while connecting
    IReadOnlyList<VpnLocation>? shown;
    bool syncing, closing;
    double phase;

    public Action<string>? WindscribePicked { get; set; }
    public Action<string>? RiotPicked { get; set; }

    public MainForm(MainViewModel vm)
    {
        this.vm = vm;
        using (var g = CreateGraphics()) scale = g.DpiX / 96f;

        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None; // every size below goes through S()
        Text = "VPNPotz";
        Icon = new Icon(Theme.Asset("icon.ico"));
        BackColor = Theme.Ground;
        ForeColor = Theme.Ink;
        Font = Theme.Font(15 * scale);
        ClientSize = new(S(940), S(600));
        MinimumSize = new(S(800), S(600));
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        side = new Panel { BackColor = Theme.Panel, Dock = DockStyle.Left, Width = S(320) };
        var title = NewLabel(18, Theme.Ink, bold: true);
        title.Text = "Exit city";
        Place(title, S(16), S(20), S(180));
        reload = new RoundButton("Refresh", ButtonKind.Quiet, scale) { Top = S(18) };
        reload.Left = S(304) - reload.Width;

        searchBox = new Panel { Bounds = new(S(16), S(62), S(288), S(40)) };
        searchBox.Paint += (_, e) => Theme.FillRound(e.Graphics, searchBox.ClientRectangle, S(8), Theme.Ground, search!.Focused ? Theme.Blue : Theme.Line);
        search = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Ground, ForeColor = Theme.Ink, Font = Theme.Font(14 * scale), Width = S(264), AccessibleName = "Search city" };
        search.Location = new(S(12), (searchBox.Height - search.Height) / 2);
        placeholder = NewLabel(14, Theme.Muted);
        placeholder.Text = "Search a city, state or country";
        placeholder.Cursor = Cursors.IBeam;
        placeholder.BackColor = Theme.Ground;
        Place(placeholder, S(9), search.Top, S(270));
        searchBox.Controls.AddRange([placeholder, search]);

        cities = new CityList(scale) { Location = new(S(16), S(112)), Width = S(298) };
        empty = NewLabel(14, Theme.Muted);
        add = new RoundButton("Add WireGuard location", ButtonKind.Secondary, scale) { Left = S(16), Width = S(288) };
        side.Controls.AddRange([title, reload, searchBox, empty, cities, add]);

        headline = NewLabel(32, Theme.Ink, bold: true);
        detail = NewLabel(15, Theme.Muted);
        error = NewLabel(14, Theme.ErrorInk);
        error.BackColor = Theme.ErrorBack;
        error.Padding = new(S(14), S(11), S(14), S(11));
        logo = new LogoView(new(S(180), S(149))) { BackColor = Theme.Ground };
        stepNames = [NewLabel(13, Theme.Yellow, true), NewLabel(13, Theme.Blue, true), NewLabel(13, Theme.Red, true)];
        stepValues = [NewLabel(15, Theme.Ink), NewLabel(15, Theme.Ink), NewLabel(15, Theme.Ink)];
        (stepNames[0].Text, stepNames[1].Text, stepNames[2].Text) = ("Your connection", "Login exit", "Riot Client");

        start = new("Connect and open Riot", ButtonKind.Primary, scale);
        cancel = new("Cancel", ButtonKind.Secondary, scale);
        finish = new("I'm logged in", ButtonKind.Primary, scale);
        retry = new("Try again", ButtonKind.Primary, scale);
        download = new("Get Windscribe", ButtonKind.Secondary, scale);
        pickWindscribe = new("Find on my PC", ButtonKind.Secondary, scale);
        pickRiot = new("Find Riot Client", ButtonKind.Secondary, scale);
        confirmOff = new("It's already off", ButtonKind.Secondary, scale);
        remove = new("Remove location", ButtonKind.Secondary, scale);
        getWireGuard = new("Get WireGuard", ButtonKind.Secondary, scale);
        actions = [start, cancel, finish, retry, download, pickWindscribe, pickRiot, getWireGuard, confirmOff, remove];

        Controls.Add(side);
        Controls.AddRange([headline, detail, logo, .. stepNames, .. stepValues, error, .. actions]);
        ResumeLayout(false);

        placeholder.Click += (_, _) => search.Focus();
        search.GotFocus += (_, _) => searchBox.Invalidate();
        search.LostFocus += (_, _) => searchBox.Invalidate();
        search.TextChanged += (_, _) => vm.SearchText = search.Text;
        cities.SelectedIndexChanged += (_, _) =>
        {
            cities.Invalidate();
            if (!syncing) vm.SelectedInList = cities.SelectedItem as VpnLocation;
        };
        reload.Click += async (_, _) => await vm.LoadAsync();
        retry.Click += async (_, _) => { if (vm.IsUnavailable) await vm.LoadAsync(); else await vm.FinishAsync(); };
        start.Click += async (_, _) => await vm.StartAsync();
        finish.Click += async (_, _) => await vm.FinishAsync();
        cancel.Click += (_, _) => vm.Cancel();
        confirmOff.Click += (_, _) => vm.ConfirmVpnIsOff();
        download.Click += (_, _) => OpenPage("https://windscribe.com/download");
        getWireGuard.Click += (_, _) => OpenPage("https://www.wireguard.com/install/");
        remove.Click += async (_, _) => await vm.RemoveSelectedAsync();
        add.Click += async (_, _) => await AddLocationsAsync();
        pickWindscribe.Click += async (_, _) =>
        {
            if (Pick("windscribe-cli.exe") is not { } path) return;
            WindscribePicked?.Invoke(path);
            await vm.LoadAsync();
        };
        pickRiot.Click += async (_, _) =>
        {
            if (Pick("RiotClientServices.exe") is not { } path) return;
            RiotPicked?.Invoke(path);
            await vm.StartAsync();
        };
        pulse.Tick += (_, _) => { phase += 0.28; PaintLogo(); };
        vm.PropertyChanged += (_, _) => Sync();
        Sync();
    }

    int S(float v) => (int)Math.Round(v * scale);

    Label NewLabel(float px, Color color, bool bold = false) =>
        new() { Font = Theme.Font(px * scale, bold), ForeColor = color, UseMnemonic = false, Margin = Padding.Empty };

    // --- View model to screen ---
    void Sync()
    {
        if (IsDisposed) return;
        SuspendLayout();
        syncing = true;
        if (!ReferenceEquals(shown, vm.Locations))
        {
            shown = vm.Locations;
            cities.BeginUpdate();
            cities.Items.Clear();
            cities.Items.AddRange([.. shown]);
            cities.EndUpdate();
        }
        var index = vm.SelectedInList is { } s ? cities.Items.IndexOf(s) : -1;
        if (cities.SelectedIndex != index) cities.SelectedIndex = index;
        syncing = false;

        cities.Enabled = search.Enabled = vm.CanChoose;
        placeholder.Visible = search.TextLength == 0;
        reload.Enabled = vm.CanReload;
        add.Enabled = vm.CanImport;
        cities.Visible = vm.EmptyText is null;
        empty.Text = vm.EmptyText is { } t ? t + "\n\nTry a city or state nearby, or add a WireGuard location." : "";

        headline.Text = vm.Headline;
        detail.Text = vm.Detail;
        (stepValues[0].Text, stepValues[1].Text, stepValues[2].Text) = (vm.OriginText, vm.ExitText, vm.RiotText);
        error.Text = vm.Error ?? "";
        error.Visible = vm.Error is not null;

        var stuck = vm.State == AppState.Stuck;
        start.Visible = vm.ShowStart;
        start.Enabled = vm.CanStart;
        cancel.Visible = vm.IsConnecting;
        cancel.Enabled = vm.CanCancel;
        finish.Visible = vm.IsActive;
        retry.Text = stuck ? "Disconnect" : "Try again";
        retry.Visible = vm.IsUnavailable || stuck;
        download.Visible = pickWindscribe.Visible = vm.NeedsWindscribe;
        pickRiot.Visible = vm.NeedsRiot && vm.State == AppState.Ready;
        confirmOff.Visible = vm.CanConfirmOff && (stuck || vm.IsActive);
        remove.Visible = vm.CanRemove;
        getWireGuard.Visible = vm.NeedsWireGuard && vm.State == AppState.Ready;

        pulse.Enabled = vm.IsConnecting;
        PaintLogo();
        ResumeLayout(false);
        Arrange();
    }

    void PaintLogo()
    {
        var busy = (float)(0.42 + 0.24 * Math.Sin(phase));
        float Piece(bool lit, bool working) => lit ? 1 : working ? busy : Dim;
        logo.Show(Piece(vm.OriginLit, vm.OriginBusy), Piece(vm.ExitLit, vm.ExitBusy), Piece(vm.RiotLit, false));
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (confirmOff is not null) Arrange();
    }

    void Arrange()
    {
        add.Top = side.Height - add.Height - S(16);
        cities.Height = Math.Max(0, add.Top - cities.Top - S(12));
        Place(empty, S(24), S(120), S(268));
        int left = side.Width + S(44), width = ClientSize.Width - left - S(44);

        Place(headline, left, S(32), width);
        Place(detail, left, headline.Bottom + S(6), width);

        int x = left, y = ClientSize.Height - S(32);
        // Buttons sit on the bottom edge and wrap upwards when the window is narrow.
        var rows = new List<List<RoundButton>> { new() };
        foreach (var b in actions.Where(b => IsShown(b)))
        {
            if (x > left && x + b.Width > left + width) { rows.Add([]); x = left; }
            b.Left = x;
            x += b.Width + S(12);
            rows[rows.Count - 1].Add(b);
        }
        foreach (var row in Enumerable.Reverse(rows))
        {
            y -= S(48);
            foreach (var b in row) b.Top = y;
            y -= S(12);
        }
        if (vm.Error is not null)
        {
            Place(error, left, 0, width);
            error.Top = y - S(4) - error.Height;
            y = error.Top;
        }

        int textLeft = left + logo.Width + S(32), textWidth = left + width - textLeft;
        foreach (var l in stepNames.Concat(stepValues)) Place(l, textLeft, l.Top, textWidth);
        var height = stepNames.Sum(l => l.Height) + stepValues.Sum(l => l.Height) + S(2) * 3 + S(16) * 2;
        var top = Math.Max(detail.Bottom + S(16), detail.Bottom + (y - detail.Bottom - height) / 2);
        logo.Location = new(left, top + (height - logo.Height) / 2);
        for (var i = 0; i < 3; i++)
        {
            stepNames[i].Top = top;
            stepValues[i].Top = stepNames[i].Bottom + S(2);
            top = stepValues[i].Bottom + S(16);
        }
    }

    // Control.Visible is false until the window itself is shown, so ask the view model.
    bool IsShown(RoundButton b) =>
        b == start ? vm.ShowStart : b == cancel ? vm.IsConnecting : b == finish ? vm.IsActive
        : b == retry ? vm.IsUnavailable || vm.State == AppState.Stuck
        : b == download || b == pickWindscribe ? vm.NeedsWindscribe
        : b == remove ? vm.CanRemove : b == getWireGuard ? vm.NeedsWireGuard && vm.State == AppState.Ready
        : b == pickRiot ? vm.NeedsRiot && vm.State == AppState.Ready
        : vm.CanConfirmOff && (vm.IsActive || vm.State == AppState.Stuck);

    // Measured here because AutoSize lags behind when text and width change in the same pass.
    static void Place(Label label, int left, int top, int width)
    {
        var inner = new Size(Math.Max(1, width - label.Padding.Horizontal), int.MaxValue);
        var size = TextRenderer.MeasureText(label.Text, label.Font, inner, TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        label.SetBounds(left, top, width, size.Height + label.Padding.Vertical);
    }

    // --- Window ---
    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await vm.LoadAsync();
        if (search.CanFocus) search.Focus();
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!vm.MustCleanUp) return;
        if (e.CloseReason is CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing)
        {
            vm.DisconnectNow();
            return;
        }
        e.Cancel = true;
        if (closing) return;
        closing = true;
        var clean = await vm.CleanUpAsync();
        closing = false;
        if (clean) Close();
    }

    async Task AddLocationsAsync()
    {
        using var dialog = new OpenFileDialog { Title = "Choose WireGuard files", Filter = "WireGuard files (*.conf)|*.conf", Multiselect = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await vm.ImportAsync(dialog.FileNames);
        search.Text = vm.SearchText;
    }

    string? Pick(string exe)
    {
        using var dialog = new OpenFileDialog { Title = $"Choose {exe}", Filter = $"{exe}|{exe}" };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    }

    static void OpenPage(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception) { }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
        try
        {
            // Dark title bar and scroll bar. Older Windows builds ignore or lack these.
            var on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
            SetWindowTheme(cities.Handle, "DarkMode_Explorer", null);
        }
        catch (Exception x) when (x is DllNotFoundException or EntryPointNotFoundException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) pulse.Dispose();
        base.Dispose(disposing);
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string? ids);
}
