using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BuscadorDrivers;

/// <summary>Paleta e fontes do app.</summary>
public static class Theme
{
    public static readonly Color Background = Color.FromArgb(244, 246, 251);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
    public static readonly Color AccentSoft = Color.FromArgb(232, 240, 254);
    public static readonly Color HeaderFrom = Color.FromArgb(30, 58, 138);
    public static readonly Color HeaderTo = Color.FromArgb(37, 99, 235);
    public static readonly Color Green = Color.FromArgb(22, 163, 74);
    public static readonly Color Amber = Color.FromArgb(217, 119, 6);
    public static readonly Color Slate = Color.FromArgb(71, 85, 105);
    public static readonly Color RowAlt = Color.FromArgb(250, 251, 253);
    public static readonly Color RowSelected = Color.FromArgb(224, 234, 255);
    public static readonly Color HeaderRow = Color.FromArgb(248, 250, 252);

    public const string FontName = "Segoe UI";
    public static Font Font(float size, FontStyle style = FontStyle.Regular) => new(FontName, size, style);

    /// <summary>Cores do "selo" de status na tabela: (fundo, texto, rótulo).</summary>
    public static (Color Back, Color Fore, string Label) StatusPill(DriverStatus s) => s switch
    {
        DriverStatus.UpdateAvailable => (Color.FromArgb(219, 234, 254), Color.FromArgb(29, 78, 216), "Atualização disponível"),
        DriverStatus.Old => (Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9), "Driver antigo"),
        DriverStatus.Disconnected => (Color.FromArgb(241, 245, 249), Color.FromArgb(71, 85, 105), "Desconectado"),
        _ => (Color.FromArgb(220, 252, 231), Color.FromArgb(21, 128, 61), "Atualizado"),
    };

    /// <summary>Nome amigável da classe de dispositivo do Windows.</summary>
    public static string FriendlyClass(string deviceClass) => deviceClass.ToUpperInvariant() switch
    {
        "DISPLAY" or "VIDEO" => "Vídeo",
        "MEDIA" or "AUDIOPROCESSINGOBJECT" or "AUDIOENDPOINT" => "Áudio",
        "NET" => "Rede",
        "SYSTEM" => "Sistema",
        "USB" => "USB",
        "HDC" or "SCSIADAPTER" => "Controlador de armazenamento",
        "DISKDRIVE" => "Disco",
        "BLUETOOTH" => "Bluetooth",
        "HIDCLASS" => "Dispositivo de entrada",
        "KEYBOARD" => "Teclado",
        "MOUSE" => "Mouse",
        "MONITOR" => "Monitor",
        "PROCESSOR" => "Processador",
        "PRINTQUEUE" or "PRINTER" => "Impressora",
        "FIRMWARE" => "Firmware",
        "CAMERA" or "IMAGE" => "Câmera",
        "BATTERY" => "Bateria",
        "VOLUME" or "VOLUMESNAPSHOT" => "Volume",
        "SOFTWAREDEVICE" => "Dispositivo de software",
        "COMPUTER" => "Computador",
        "WPD" => "Dispositivo portátil",
        "OTHERHARDWARE" => "Outro hardware",
        "" => "",
        _ => deviceClass.Length > 1 ? char.ToUpper(deviceClass[0]) + deviceClass[1..].ToLowerInvariant() : deviceClass,
    };

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Botão arredondado e plano.</summary>
public sealed class ModernButton : Button
{
    private bool _hover, _down;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Fill { get; set; } = Theme.Accent;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillHover { get; set; } = Theme.AccentHover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TextColor { get; set; } = Color.White;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.Empty;

    public ModernButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = Theme.Font(9.75f, FontStyle.Bold);
        BackColor = Color.Transparent;
    }

    public static ModernButton Primary(string text) => new() { Text = text };

    public static ModernButton Secondary(string text) => new()
    {
        Text = text,
        Fill = Theme.Surface,
        FillHover = Theme.AccentSoft,
        TextColor = Theme.Text,
        BorderColor = Theme.Border,
        Font = Theme.Font(9.75f),
    };

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var fill = !Enabled ? Color.FromArgb(226, 232, 240)
            : _down || _hover ? FillHover : Fill;
        var text = !Enabled ? Color.FromArgb(148, 163, 184) : TextColor;

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundRect(r, LogicalToDeviceUnits(8));
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (BorderColor != Color.Empty && Enabled)
            using (var pen = new Pen(_hover ? Theme.Accent : BorderColor)) g.DrawPath(pen, path);

        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var t = TextRenderer.MeasureText(Text, Font);
        return new Size(t.Width + LogicalToDeviceUnits(32), LogicalToDeviceUnits(36));
    }
}

/// <summary>Cartão de resumo clicável (número grande + legenda).</summary>
public sealed class StatCard : Control
{
    private bool _hover;
    private string _value = "–";
    private bool _selected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Caption { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color AccentColor { get; set; } = Theme.Accent;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value { get => _value; set { _value = value; Invalidate(); } }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }

    public StatCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Background);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        int u(int v) => LogicalToDeviceUnits(v);

        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        using var path = Theme.RoundRect(r, u(10));
        using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, path);

        // Faixa colorida à esquerda
        var oldClip = g.Clip;
        g.SetClip(path);
        using (var b = new SolidBrush(AccentColor)) g.FillRectangle(b, r.X, r.Y, u(5), r.Height);
        g.Clip = oldClip;

        var borderColor = _selected ? AccentColor : _hover ? Color.FromArgb(203, 213, 225) : Theme.Border;
        using (var pen = new Pen(borderColor, _selected ? 2f : 1f)) g.DrawPath(pen, path);

        int x = u(20);
        using var titleFont = Theme.Font(9f, FontStyle.Bold);
        using var valueFont = Theme.Font(22f, FontStyle.Bold);
        using var captionFont = Theme.Font(8.5f);
        TextRenderer.DrawText(g, Title.ToUpperInvariant(), titleFont, new Point(x, u(12)), Theme.Muted);
        TextRenderer.DrawText(g, Value, valueFont, new Point(x - u(3), u(28)), AccentColor);
        var valueWidth = TextRenderer.MeasureText(Value, valueFont).Width;
        TextRenderer.DrawText(g, Caption, captionFont,
            new Rectangle(x + valueWidth - u(4), u(44), Width - x - valueWidth, u(20)), Theme.Muted,
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}

/// <summary>Abas de filtro com contador (ex.: "Atualizações  3").</summary>
public sealed class FilterTabs : Control
{
    private readonly List<(string Text, int Count)> _tabs = new();
    private readonly List<Rectangle> _bounds = new();
    private int _selected;
    private int _hover = -1;

    public event EventHandler? SelectedIndexChanged;

    public FilterTabs()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Cursor = Cursors.Hand;
    }

    public void SetTabs(IEnumerable<string> names)
    {
        _tabs.Clear();
        foreach (var n in names) _tabs.Add((n, -1));
        Invalidate();
    }

    public void SetCount(int index, int count)
    {
        _tabs[index] = (_tabs[index].Text, count);
        Invalidate();
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value == _selected || value < 0 || value >= _tabs.Count) return;
            _selected = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = _bounds.FindIndex(b => b.Contains(e.Location));
        if (h != _hover) { _hover = h; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int i = _bounds.FindIndex(b => b.Contains(e.Location));
        if (i >= 0) SelectedIndex = i;
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int u(int v) => LogicalToDeviceUnits(v);

        using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

        using var font = Theme.Font(9.5f);
        using var bold = Theme.Font(9.5f, FontStyle.Bold);
        using var countFont = Theme.Font(8f, FontStyle.Bold);
        _bounds.Clear();
        int x = u(8);
        for (int i = 0; i < _tabs.Count; i++)
        {
            var (text, count) = _tabs[i];
            bool sel = i == _selected;
            var f = sel ? bold : font;
            var tw = TextRenderer.MeasureText(text, f).Width;
            string countText = count >= 0 ? count.ToString() : "";
            int cw = countText.Length > 0 ? TextRenderer.MeasureText(countText, countFont).Width + u(10) : 0;
            int w = tw + (cw > 0 ? cw + u(6) : 0) + u(24);
            var r = new Rectangle(x, 0, w, Height);
            _bounds.Add(r);

            if (i == _hover && !sel)
                using (var b = new SolidBrush(Theme.RowAlt)) g.FillRectangle(b, r.X, r.Y, r.Width, r.Height - 1);

            var color = sel ? Theme.Accent : Theme.Muted;
            TextRenderer.DrawText(g, text, f, new Rectangle(r.X + u(12), 0, tw, Height), color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            if (cw > 0)
            {
                int ch = u(18);
                var cr = new Rectangle(r.X + u(12) + tw + u(6), (Height - ch) / 2, cw, ch);
                using (var path = Theme.RoundRect(cr, ch / 2f))
                using (var b = new SolidBrush(sel ? Theme.AccentSoft : Color.FromArgb(241, 245, 249)))
                    g.FillPath(b, path);
                TextRenderer.DrawText(g, countText, countFont, cr, sel ? Theme.Accent : Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine);
            }

            if (sel)
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, r.X + u(8), Height - u(3), r.Width - u(16), u(3));
            x += w;
        }
    }
}

/// <summary>Tabela de resultados desenhada à mão: linhas altas, selos de status, sem grade.</summary>
public sealed class ResultsListView : ListView
{
    public ResultsListView()
    {
        OwnerDraw = true;
        View = View.Details;
        FullRowSelect = true;
        MultiSelect = false;
        HideSelection = false;
        BorderStyle = BorderStyle.None;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        DoubleBuffered = true;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        // Altura da linha: o ListView usa a altura da imagem como altura mínima
        SmallImageList = new ImageList { ImageSize = new Size(1, 50) };
    }

    /// <summary>Índice da coluna que estica para ocupar o espaço livre.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int FillColumn { get; set; } = 1;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        SmallImageList!.ImageSize = new Size(1, LogicalToDeviceUnits(52));
        FitColumns();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitColumns();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    public void FitColumns()
    {
        if (Columns.Count <= FillColumn || !IsHandleCreated) return;
        int others = 0;
        for (int i = 0; i < Columns.Count; i++) if (i != FillColumn) others += Columns[i].Width;
        // Reserva sempre o espaço da barra vertical para nunca surgir a horizontal
        bool vScroll = (GetWindowLong(Handle, -16) & 0x00200000) != 0; // WS_VSCROLL
        int w = ClientSize.Width - others - (vScroll ? 0 : SystemInformation.VerticalScrollBarWidth) - 2;
        Columns[FillColumn].Width = Math.Max(LogicalToDeviceUnits(200), w);
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        var g = e.Graphics;
        using (var b = new SolidBrush(Theme.HeaderRow)) g.FillRectangle(b, e.Bounds);
        using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        using var f = Theme.Font(8.5f, FontStyle.Bold);
        var r = Rectangle.Inflate(e.Bounds, -LogicalToDeviceUnits(10), 0);
        TextRenderer.DrawText(g, e.Header?.Text?.ToUpperInvariant(), f, r, Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e) { /* tudo é desenhado em OnDrawSubItem */ }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null || e.SubItem is null) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int u(int v) => LogicalToDeviceUnits(v);

        var back = e.Item.Selected ? Theme.RowSelected : e.ItemIndex % 2 == 1 ? Theme.RowAlt : Theme.Surface;
        using (var b = new SolidBrush(back)) g.FillRectangle(b, e.Bounds);
        using (var pen = new Pen(Color.FromArgb(241, 245, 249)))
            g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        var r = e.Item.Tag as ScanResult;
        var cell = Rectangle.Inflate(e.Bounds, -u(10), 0);

        if (e.ColumnIndex == 0 && r != null)
        {
            // Selo de status
            var (pillBack, pillFore, label) = Theme.StatusPill(r.Status);
            using var f = Theme.Font(8.5f, FontStyle.Bold);
            var size = TextRenderer.MeasureText(label, f);
            int dot = u(7);
            int h = u(24);
            var pill = new Rectangle(cell.X, e.Bounds.Y + (e.Bounds.Height - h) / 2,
                Math.Min(size.Width + dot + u(18), cell.Width), h);
            using (var path = Theme.RoundRect(pill, h / 2f))
            using (var b = new SolidBrush(pillBack)) g.FillPath(b, path);
            using (var b = new SolidBrush(pillFore))
                g.FillEllipse(b, pill.X + u(9), pill.Y + (h - dot) / 2, dot, dot);
            TextRenderer.DrawText(g, label, f,
                new Rectangle(pill.X + u(9) + dot + u(4), pill.Y, pill.Width - dot - u(13), h), pillFore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            return;
        }

        if (r == null) return;
        const TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        // Células de duas linhas: texto principal + detalhe em cinza
        (string Main, string Sub, Color MainColor, bool Bold) content = e.ColumnIndex switch
        {
            1 => (r.DeviceName,
                  string.Join("  ·  ", new[] { Theme.FriendlyClass(r.DeviceClass), r.Provider }.Where(s => s.Length > 0)),
                  Theme.Text, true),
            2 => (Display(VersionOnly(r.InstalledVersion)), ReportWriter.FormatDate(r.InstalledDate), Theme.Text, false),
            3 => (Display(r.AvailableVersion), ReportWriter.FormatDate(r.AvailableDate),
                  r.Status == DriverStatus.UpdateAvailable ? Theme.Accent : Theme.Text,
                  r.Status == DriverStatus.UpdateAvailable),
            4 => (Display(r.Source), "", Theme.Muted, false),
            _ => (e.SubItem.Text, "", Theme.Muted, false),
        };

        using var mainFont = Theme.Font(9.5f, content.Bold ? FontStyle.Bold : FontStyle.Regular);
        using var subFont = Theme.Font(8.5f);
        if (content.Sub.Length == 0)
        {
            TextRenderer.DrawText(g, content.Main, mainFont, cell, content.MainColor, flags | TextFormatFlags.VerticalCenter);
            return;
        }
        int lineH = TextRenderer.MeasureText("Ag", mainFont).Height;
        int subH = TextRenderer.MeasureText("Ag", subFont).Height;
        int top = e.Bounds.Y + (e.Bounds.Height - lineH - subH) / 2;
        TextRenderer.DrawText(g, content.Main, mainFont, new Rectangle(cell.X, top, cell.Width, lineH), content.MainColor, flags);
        TextRenderer.DrawText(g, content.Sub, subFont, new Rectangle(cell.X, top + lineH, cell.Width, subH), Theme.Muted, flags);
    }

    private static string Display(string s) => string.IsNullOrEmpty(s) ? "—" : s;

    /// <summary>"582.78 (32.0.15.8278)" → "582.78"; a versão do Windows fica no detalhe.</summary>
    private static string VersionOnly(string v)
    {
        int i = v.IndexOf(" (", StringComparison.Ordinal);
        return i > 0 ? v[..i] : v;
    }

    // Evita o "piscar" e falhas de redesenho comuns em ListView com OwnerDraw
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var item = GetItemAt(e.X, e.Y);
        if (item != null && item.Selected) Invalidate(item.Bounds);
    }
}
