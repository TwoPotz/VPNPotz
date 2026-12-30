using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using VPNPotz.Core;

namespace VPNPotz.App;

static class Theme
{
    // Yellow, blue and red come from the TwoBotz logo.
    public static readonly Color Ground = Color.FromArgb(0x13, 0x15, 0x1B), Panel = Color.FromArgb(0x1A, 0x1D, 0x25),
        Raised = Color.FromArgb(0x25, 0x2A, 0x35), Line = Color.FromArgb(0x4A, 0x52, 0x66),
        Ink = Color.FromArgb(0xF3, 0xF4, 0xF7), Muted = Color.FromArgb(0xA0, 0xA7, 0xB6), Faint = Color.FromArgb(0x6C, 0x75, 0x88),
        Yellow = Color.FromArgb(0xFF, 0xC3, 0x41), Blue = Color.FromArgb(0x2E, 0x9B, 0xE6), Red = Color.FromArgb(0xFF, 0x46, 0x54),
        OnYellow = Color.FromArgb(0x1B, 0x15, 0x03), Selected = Color.FromArgb(0x17, 0x46, 0x6B), OnSelected = Color.FromArgb(0xC9, 0xDD, 0xED),
        ErrorBack = Color.FromArgb(0x3A, 0x1B, 0x22), ErrorInk = Color.FromArgb(0xFF, 0xD9, 0xDC);

    /// <summary>Fonts are in pixels: every size goes through the same DPI scale.</summary>
    public static Font Font(float px, bool bold = false) =>
        new(bold ? "Segoe UI Semibold" : "Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);

    public static System.IO.Stream Asset(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!;

    public static void FillRound(Graphics g, Rectangle r, int radius, Color fill, Color? border = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        r.Width--; r.Height--;
        using var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);
        if (border is not { } c) return;
        using var pen = new Pen(c);
        g.DrawPath(pen, path);
    }
}

enum ButtonKind { Primary, Secondary, Quiet }

sealed class RoundButton : Button
{
    readonly ButtonKind kind;
    readonly float scale;
    bool hover, down;

    public RoundButton(string text, ButtonKind kind, float scale)
    {
        (this.kind, this.scale) = (kind, scale);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Text = text;
        AccessibleName = text;
        Cursor = Cursors.Hand;
        Font = Theme.Font((kind == ButtonKind.Quiet ? 13 : kind == ButtonKind.Primary ? 16 : 14) * scale, kind == ButtonKind.Primary);
        var size = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding);
        var pad = kind == ButtonKind.Quiet ? 10 : kind == ButtonKind.Primary ? 26 : 20;
        Size = new(size.Width + (int)(pad * 2 * scale), (int)((kind == ButtonKind.Quiet ? 32 : 48) * scale));
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var back = Parent?.BackColor ?? Theme.Ground;
        e.Graphics.Clear(back);
        var (fill, ink) = kind switch
        {
            ButtonKind.Primary when Enabled => (down ? Color.FromArgb(0xE8, 0xAC, 0x28) : hover ? Color.FromArgb(0xFF, 0xD0, 0x6A) : Theme.Yellow, Theme.OnYellow),
            ButtonKind.Quiet => (hover && Enabled ? Theme.Raised : back, Enabled ? Theme.Muted : Theme.Faint),
            _ => (hover && Enabled ? Color.FromArgb(0x30, 0x37, 0x46) : Theme.Raised, Enabled ? Theme.Ink : Color.FromArgb(0x87, 0x90, 0xA2)),
        };
        var focus = Focused && ShowFocusCues;
        Theme.FillRound(e.Graphics, ClientRectangle, (int)(8 * scale), fill, focus ? Theme.Ink : null);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

/// <summary>The logo doubles as progress: each piece lights up when its step is confirmed.</summary>
sealed class LogoView : Control
{
    readonly Bitmap[] pieces;
    readonly float[] opacity = [1, 1, 1];

    public LogoView(Size size)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        Size = size;
        AccessibleName = "TwoBotz logo";
        pieces = [Load("yellow"), Load("blue"), Load("red")];
    }

    // Scaled once: drawing the full-size image on every frame would waste CPU.
    Bitmap Load(string color)
    {
        using var full = Image.FromStream(Theme.Asset($"logo-{color}.png"));
        var small = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(small);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(full, 0, 0, Width, Height);
        return small;
    }

    public void Show(float yellow, float blue, float red)
    {
        if (opacity[0] == yellow && opacity[1] == blue && opacity[2] == red) return;
        (opacity[0], opacity[1], opacity[2]) = (yellow, blue, red);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        for (var i = 0; i < pieces.Length; i++)
        {
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity[i] });
            e.Graphics.DrawImage(pieces[i], new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, attributes);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var p in pieces) p.Dispose();
        base.Dispose(disposing);
    }
}

sealed class CityList : ListBox
{
    readonly float scale;
    readonly Font city, detail;
    readonly Bitmap flags;
    const int FlagsPerRow = 10;

    public CityList(float scale)
    {
        this.scale = scale;
        (city, detail) = (Theme.Font(15 * scale, true), Theme.Font(12.5f * scale));
        flags = LoadFlags();
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = (int)(56 * scale);
        IntegralHeight = false;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.Panel;
        AccessibleName = "Available cities";
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
        try { SetWindowTheme(Handle, "DarkMode_Explorer", null); } // Dark scroll bar, where Windows has one.
        catch (Exception x) when (x is DllNotFoundException or EntryPointNotFoundException) { }
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string? ids);

    Size FlagSize => new((int)(28 * scale), (int)(21 * scale));

    // Every flag is scaled once, so scrolling only copies pixels.
    Bitmap LoadFlags()
    {
        using var full = Image.FromStream(Theme.Asset("flags.png"));
        int cellWidth = full.Width / FlagsPerRow, cellHeight = cellWidth * 3 / 4;
        var all = new Bitmap(FlagSize.Width * FlagsPerRow, FlagSize.Height * (full.Height / cellHeight), PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(all);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var edges = new ImageAttributes();
        edges.SetWrapMode(WrapMode.TileFlipXY);
        for (var i = 0; i < Countries.Count; i++)
            g.DrawImage(full, new Rectangle(FlagCell(i), FlagSize), i % FlagsPerRow * cellWidth, i / FlagsPerRow * cellHeight,
                cellWidth, cellHeight, GraphicsUnit.Pixel, edges);
        return all;
    }

    Point FlagCell(int i) => new(i % FlagsPerRow * FlagSize.Width, i / FlagsPerRow * FlagSize.Height);

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        using var back = new SolidBrush(Theme.Panel);
        e.Graphics.FillRectangle(back, e.Bounds);
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var item = (VpnLocation)Items[e.Index];
        var selected = e.Index == SelectedIndex;
        int S(float v) => (int)(v * scale);

        var box = Rectangle.Inflate(e.Bounds, 0, -S(1));
        box.Width -= S(6);
        if (selected) Theme.FillRound(e.Graphics, box, S(8), Theme.Selected);
        var spot = new Rectangle(new(box.X + S(12), box.Y + (box.Height - FlagSize.Height) / 2), FlagSize);
        var flag = Countries.FlagIndex(item.Region.Length > 0 ? item.Region : item.City);
        if (flag >= 0) e.Graphics.DrawImage(flags, spot, new Rectangle(FlagCell(flag), FlagSize), GraphicsUnit.Pixel);
        else Theme.FillRound(e.Graphics, spot, S(2), Theme.Raised);
        if (!selected && !Enabled)
        {
            using var veil = new SolidBrush(Color.FromArgb(150, Theme.Panel));
            e.Graphics.FillRectangle(veil, spot);
        }

        const TextFormatFlags format = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        var line = new Rectangle(spot.Right + S(12), box.Y + S(7), box.Right - spot.Right - S(24), S(22));
        TextRenderer.DrawText(e.Graphics, item.Title, city, line, selected || Enabled ? Theme.Ink : Theme.Faint, format);
        line.Offset(0, S(21));
        TextRenderer.DrawText(e.Graphics, item.Subtitle, detail, line, selected ? Theme.OnSelected : Enabled ? Theme.Muted : Theme.Faint, format);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { city.Dispose(); detail.Dispose(); flags.Dispose(); }
        base.Dispose(disposing);
    }
}
