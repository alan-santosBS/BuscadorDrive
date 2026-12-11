using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text;

namespace BuscadorDrivers;

public sealed class MainForm : Form
{
    // ── Cabeçalho ──
    private readonly Panel _header = new() { Dock = DockStyle.Top };
    private readonly PictureBox _logo = new() { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
    private readonly Label _title = new() { Text = "Buscador de Drivers", AutoSize = true, ForeColor = Color.White, BackColor = Color.Transparent };
    private readonly Label _subtitle = new() { AutoSize = true, ForeColor = Color.FromArgb(191, 219, 254), BackColor = Color.Transparent };
    private readonly ModernButton _btnScan = new()
    {
        Text = "Escanear agora",
        Fill = Color.White,
        FillHover = Color.FromArgb(219, 234, 254),
        TextColor = Theme.HeaderFrom,
    };

    // ── Cartões de resumo ──
    private readonly StatCard _cardUpdates = new() { Title = "Atualizações", Caption = "disponíveis", AccentColor = Theme.Accent };
    private readonly StatCard _cardOld = new() { Title = "Drivers antigos", Caption = "sem versão nova", AccentColor = Theme.Amber };
    private readonly StatCard _cardOk = new() { Title = "Em dia", Caption = "atualizados", AccentColor = Theme.Green };
    private readonly StatCard _cardTotal = new() { Title = "Analisados", Caption = "drivers no total", AccentColor = Theme.Slate };

    // ── Barra de ferramentas ──
    private readonly TextBox _search = new() { PlaceholderText = "Pesquisar dispositivo, categoria ou fornecedor...", BorderStyle = BorderStyle.None };
    private readonly FilterTabs _tabs = new() { Dock = DockStyle.Top };
    private readonly ModernButton _btnDownload = ModernButton.Primary("Baixar driver");
    private readonly ModernButton _btnExport = ModernButton.Secondary("Exportar relatório");
    private readonly ModernButton _btnWindowsUpdate = ModernButton.Secondary("Abrir Windows Update");

    // ── Tabela ──
    private readonly ResultsListView _list = new() { Dock = DockStyle.Fill };
    private readonly Label _emptyState = new()
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Theme.Muted,
        BackColor = Theme.Surface,
        Text = "Clique em \"Escanear agora\" para verificar os drivers deste PC.\n\n" +
               "O Buscador consulta o Windows Update, o Catálogo da Microsoft e os sites da NVIDIA e AMD.",
    };

    // ── Rodapé ──
    private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, AutoEllipsis = true };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Right, Style = ProgressBarStyle.Marquee, Visible = false };

    private List<ScanResult> _results = new();
    private CancellationTokenSource? _downloadCts;

    private static readonly string[] FilterNames =
        { "Precisam de atenção", "Atualizações", "Drivers antigos", "Em dia", "Desconectados", "Todos" };

    public MainForm()
    {
        Text = "Buscador de Drivers";
        Font = Theme.Font(9.5f);
        BackColor = Theme.Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(LogicalToDeviceUnits(1240), LogicalToDeviceUnits(760));
        MinimumSize = new Size(LogicalToDeviceUnits(960), LogicalToDeviceUnits(560));
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath); }
        catch { /* sem ícone */ }

        BuildHeader();
        var cards = BuildCards();
        var toolbar = BuildToolbar();
        var tableHost = BuildTable();
        var footer = BuildFooter();

        // Ordem de docking: o último adicionado fica mais "por fora"
        Controls.Add(tableHost);
        Controls.Add(toolbar);
        Controls.Add(cards);
        Controls.Add(_header);
        Controls.Add(footer);

        _btnScan.Click += async (_, _) => await ScanAsync();
        _btnExport.Click += (_, _) => Export();
        _btnWindowsUpdate.Click += (_, _) => OpenWindowsUpdate();
        _btnDownload.Click += async (_, _) =>
        {
            if (_downloadCts != null) _downloadCts.Cancel();
            else await DownloadSelectedAsync();
        };

        _btnDownload.Enabled = _btnExport.Enabled = _btnWindowsUpdate.Enabled = false;
        SetStatus("Pronto para escanear.");

        if (Environment.GetEnvironmentVariable("BUSCADOR_AUTOSCAN") == "1")
            Shown += async (_, _) => await ScanAsync();
    }

    private int U(int v) => LogicalToDeviceUnits(v);

    // ───────────────────────────── Layout ─────────────────────────────

    private void BuildHeader()
    {
        _header.Height = U(84);
        _header.BackColor = Theme.HeaderTo; // cor por trás dos cantos do botão (lado direito do degradê)
        _header.Paint += (_, e) =>
        {
            using var b = new LinearGradientBrush(_header.ClientRectangle, Theme.HeaderFrom, Theme.HeaderTo, LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(b, _header.ClientRectangle);
        };
        _header.Resize += (_, _) => { LayoutHeader(); _header.Invalidate(); };

        try
        {
            using var big = new Icon(Icon!, new Size(256, 256));
            _logo.Image = big.ToBitmap();
        }
        catch { /* sem logo */ }

        _title.Font = Theme.Font(16f, FontStyle.Bold);
        _subtitle.Font = Theme.Font(9.5f);
        _subtitle.Text = "Verifique e baixe atualizações de drivers do seu PC";
        _btnScan.Font = Theme.Font(10.5f, FontStyle.Bold);

        _header.Controls.AddRange(new Control[] { _logo, _title, _subtitle, _btnScan });
        LayoutHeader();
    }

    private void LayoutHeader()
    {
        int h = _header.Height;
        _logo.Bounds = new Rectangle(U(22), (h - U(48)) / 2, U(48), U(48));
        _title.Location = new Point(U(82), h / 2 - U(26));
        _subtitle.Location = new Point(U(84), h / 2 + U(4));
        _btnScan.Size = new Size(U(170), U(42));
        _btnScan.Location = new Point(_header.Width - _btnScan.Width - U(24), (h - _btnScan.Height) / 2);
    }

    private Control BuildCards()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = U(108),
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(U(18), U(18), U(18), U(4)),
            BackColor = Theme.Background,
        };
        for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        (StatCard Card, int Filter)[] cards = { (_cardUpdates, 1), (_cardOld, 2), (_cardOk, 3), (_cardTotal, 5) };
        foreach (var (card, filter) in cards)
        {
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(U(6), 0, U(6), 0);
            card.Click += (_, _) => _tabs.SelectedIndex = filter;
            grid.Controls.Add(card);
        }
        return grid;
    }

    private Control BuildToolbar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = U(64), Padding = new Padding(U(24), U(14), U(24), U(10)), BackColor = Theme.Background };

        // Caixa de pesquisa com borda arredondada
        var searchBox = new Panel { Width = U(340), Dock = DockStyle.Left, BackColor = Theme.Background };
        searchBox.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, searchBox.Width - 1.5f, searchBox.Height - 1.5f);
            using var path = Theme.RoundRect(r, U(8));
            using (var b = new SolidBrush(Theme.Surface)) e.Graphics.FillPath(b, path);
            using (var pen = new Pen(_search.Focused ? Theme.Accent : Theme.Border)) e.Graphics.DrawPath(pen, path);
            using var icon = new Font("Segoe MDL2 Assets", 10f);
            TextRenderer.DrawText(e.Graphics, "", icon,
                new Rectangle(U(8), 0, U(22), searchBox.Height), Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        };
        _search.Font = Theme.Font(10f);
        _search.BackColor = Theme.Surface;
        _search.ForeColor = Theme.Text;
        searchBox.Controls.Add(_search);
        searchBox.Resize += (_, _) =>
        {
            _search.Location = new Point(U(34), (searchBox.Height - _search.Height) / 2);
            _search.Width = searchBox.Width - U(44);
        };
        _search.GotFocus += (_, _) => searchBox.Invalidate();
        _search.LostFocus += (_, _) => searchBox.Invalidate();
        _search.TextChanged += (_, _) => FillList();

        // Botões à direita
        var right = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = true,
            BackColor = Theme.Background,
            Padding = Padding.Empty,
        };
        foreach (var b in new[] { _btnWindowsUpdate, _btnExport, _btnDownload })
        {
            b.Size = b.GetPreferredSize(Size.Empty);
            b.Margin = new Padding(U(8), 0, 0, 0);
            right.Controls.Add(b);
        }
        _btnDownload.Width = U(190);

        bar.Controls.Add(right);
        bar.Controls.Add(searchBox);
        return bar;
    }

    private Control BuildTable()
    {
        var outer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(U(24), U(4), U(24), U(12)), BackColor = Theme.Background };
        var card = new Panel { Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = Theme.Border };
        var inner = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };

        _list.Columns.Add("Status", U(200));
        _list.Columns.Add("Dispositivo", U(360));
        _list.Columns.Add("Versão instalada", U(150));
        _list.Columns.Add("Versão disponível", U(150));
        _list.Columns.Add("Fonte", U(160));
        _list.DoubleClick += (_, _) => ShowDetails();
        _list.SelectedIndexChanged += (_, _) => UpdateDownloadButton();
        _list.ShowItemToolTips = true;

        _emptyState.Font = Theme.Font(11f);
        _tabs.Height = U(44);
        _tabs.SetTabs(FilterNames);
        _tabs.SelectedIndexChanged += (_, _) => { FillList(); HighlightCard(); };

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        body.Controls.Add(_list);
        body.Controls.Add(_emptyState);
        _emptyState.BringToFront();
        inner.Controls.Add(body);
        inner.Controls.Add(_tabs);

        card.Controls.Add(inner);
        outer.Controls.Add(card);
        return outer;
    }

    private Control BuildFooter()
    {
        var footer = new Panel { Dock = DockStyle.Bottom, Height = U(34), Padding = new Padding(U(24), 0, U(24), 0), BackColor = Theme.Surface };
        footer.Paint += (_, e) => { using var pen = new Pen(Theme.Border); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        _progress.Width = U(220);
        _progress.Height = U(10);
        var progressHost = new Panel { Dock = DockStyle.Right, Width = U(220), BackColor = Theme.Surface };
        progressHost.Controls.Add(_progress);
        progressHost.Resize += (_, _) => _progress.Bounds = new Rectangle(0, (progressHost.Height - U(10)) / 2, progressHost.Width, U(10));
        _progress.Dock = DockStyle.None;
        _status.Font = Theme.Font(9f);
        footer.Controls.Add(_status);
        footer.Controls.Add(progressHost);
        return footer;
    }

    private void SetStatus(string text) => _status.Text = text;

    private void SetBusy(bool busy, bool marquee = true)
    {
        _progress.Style = marquee ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
        _progress.Visible = busy;
    }

    private void HighlightCard()
    {
        _cardUpdates.Selected = _tabs.SelectedIndex == 1;
        _cardOld.Selected = _tabs.SelectedIndex == 2;
        _cardOk.Selected = _tabs.SelectedIndex == 3;
        _cardTotal.Selected = _tabs.SelectedIndex == 5;
    }

    // ───────────────────────────── Varredura ─────────────────────────────

    private async Task ScanAsync()
    {
        _btnScan.Enabled = false;
        _btnScan.Text = "Escaneando...";
        _btnExport.Enabled = _btnDownload.Enabled = _btnWindowsUpdate.Enabled = false;
        _list.Items.Clear();
        _emptyState.Text = "Escaneando os drivers deste PC...\n\nIsso leva cerca de um minuto.";
        _emptyState.Visible = true;
        foreach (var c in new[] { _cardUpdates, _cardOld, _cardOk, _cardTotal }) c.Value = "…";
        SetBusy(true);
        var sw = Stopwatch.StartNew();

        try
        {
            SetStatus("Lendo os drivers instalados...");
            var installed = await Task.Run(DriverInventory.GetInstalledDrivers);
            _cardTotal.Value = installed.Count.ToString();

            SetStatus($"{installed.Count} drivers encontrados. Consultando o Windows Update...");
            List<AvailableDriver>? available = null;
            string? wuError = null;
            try { available = await Task.Run(WindowsUpdateChecker.SearchDriverUpdates); }
            catch (Exception ex) { wuError = ex.Message; }

            SetStatus("Consultando os sites da NVIDIA e AMD pela placa de vídeo...");
            List<VendorCheck>? vendorChecks = null;
            try { vendorChecks = await VendorChecker.CheckGraphicsAsync(); }
            catch { /* sem internet ou site fora do ar: segue só com o Windows Update */ }

            SetStatus("Procurando versões mais novas dos drivers antigos no Catálogo da Microsoft...");
            var catalogUpdates = await DriverAnalyzer.SearchCatalogForOldDriversAsync(installed);

            _results = DriverAnalyzer.Analyze(installed, available, vendorChecks, catalogUpdates);

            int updates = _results.Count(r => r.Status == DriverStatus.UpdateAvailable);
            int old = _results.Count(r => r.Status == DriverStatus.Old);
            int ok = _results.Count(r => r.Status == DriverStatus.UpToDate);
            _cardUpdates.Value = updates.ToString();
            _cardOld.Value = old.ToString();
            _cardOk.Value = ok.ToString();
            _cardTotal.Value = installed.Count.ToString();

            int disconnected = _results.Count(r => r.Status == DriverStatus.Disconnected);
            _tabs.SetCount(0, updates + old);
            _tabs.SetCount(1, updates);
            _tabs.SetCount(2, old);
            _tabs.SetCount(3, ok);
            _tabs.SetCount(4, disconnected);
            _tabs.SetCount(5, _results.Count);

            _subtitle.Text = updates > 0
                ? (updates == 1 ? "1 atualização disponível" : $"{updates} atualizações disponíveis") +
                  $"  ·  último escaneamento às {DateTime.Now:HH:mm}"
                : $"Tudo em dia  ·  último escaneamento às {DateTime.Now:HH:mm}";

            _emptyState.Text = "Nenhum driver corresponde ao filtro ou à pesquisa.";
            FillList();
            HighlightCard();
            _btnWindowsUpdate.Enabled = true;
            _btnExport.Enabled = true;

            SetStatus($"Escaneamento concluído em {sw.Elapsed.TotalSeconds:0} s. Selecione um driver e clique em \"Baixar driver\".");
            if (wuError != null)
            {
                SetStatus("Windows Update indisponível: resultados parciais.");
                MessageBox.Show(this,
                    "Não foi possível consultar o Windows Update:\n\n" + wuError +
                    "\n\nO resultado mostra apenas as outras fontes.",
                    "Windows Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            _emptyState.Text = "Não foi possível escanear.\n\n" + ex.Message;
            SetStatus("Erro: " + ex.Message);
            MessageBox.Show(this, ex.ToString(), "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
            _btnScan.Text = "Escanear novamente";
            _btnScan.Enabled = true;
        }
    }

    private void FillList()
    {
        IEnumerable<ScanResult> rows = _tabs.SelectedIndex switch
        {
            0 => _results.Where(r => r.Status is DriverStatus.UpdateAvailable or DriverStatus.Old),
            1 => _results.Where(r => r.Status == DriverStatus.UpdateAvailable),
            2 => _results.Where(r => r.Status == DriverStatus.Old),
            3 => _results.Where(r => r.Status == DriverStatus.UpToDate),
            4 => _results.Where(r => r.Status == DriverStatus.Disconnected),
            _ => _results,
        };

        var q = _search.Text.Trim();
        if (q.Length > 0)
            rows = rows.Where(r =>
                r.DeviceName.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
                r.DeviceClass.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
                r.Provider.Contains(q, StringComparison.CurrentCultureIgnoreCase));

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var r in rows)
        {
            var item = new ListViewItem(Theme.StatusPill(r.Status).Label) { Tag = r };
            item.SubItems.Add(r.DeviceName);
            item.SubItems.Add(r.InstalledVersion);
            item.SubItems.Add(r.AvailableVersion);
            item.SubItems.Add(r.Source);
            if (!string.IsNullOrEmpty(r.Note)) item.ToolTipText = r.Note;
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        _list.FitColumns(); // a barra de rolagem vertical pode ter aparecido ou sumido
        BeginInvoke(_list.FitColumns);

        _emptyState.Visible = _list.Items.Count == 0;
        UpdateDownloadButton();
    }

    // ───────────────────────────── Download ─────────────────────────────

    private ScanResult? SelectedResult =>
        _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as ScanResult : null;

    private void UpdateDownloadButton()
    {
        if (_downloadCts != null) return; // durante o download o botão é "Cancelar"
        var r = SelectedResult;
        _btnDownload.Enabled = r?.CanDownload == true;
        _btnDownload.Text = r?.Status == DriverStatus.Old ? "Procurar no catálogo" : "Baixar driver";
        if (r == null) return;

        SetStatus(r switch
        {
            { Status: DriverStatus.Old, CanDownload: true } =>
                "Nenhuma versão mais nova foi encontrada. \"Procurar no catálogo\" abre a busca do Catálogo da Microsoft para este hardware.",
            { CanDownload: true, Status: DriverStatus.UpToDate } =>
                "Driver já atualizado. \"Baixar driver\" baixa novamente a versão atual do fabricante.",
            { CanDownload: true } => $"{r.DeviceName}: clique em \"Baixar driver\" para salvar na pasta Downloads.",
            _ => "Este driver já está na versão mais recente: não há nada para baixar.",
        });
    }

    private async Task DownloadSelectedAsync()
    {
        var r = SelectedResult;
        if (r == null || !r.CanDownload) return;

        if (r.Status == DriverStatus.Old)
        {
            if (MessageBox.Show(this,
                    $"Não foi encontrada uma versão mais nova para \"{r.DeviceName}\" no Windows Update nem no " +
                    "Catálogo do Microsoft Update. Provavelmente é a versão final que o fabricante lançou para este hardware.\n\n" +
                    "Deseja abrir a busca do Catálogo da Microsoft para este hardware e conferir manualmente?",
                    "Procurar no catálogo", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(r.Url) { UseShellExecute = true });
            return;
        }

        _downloadCts = new CancellationTokenSource();
        _btnDownload.Text = "Cancelar download";
        _btnDownload.Fill = Color.FromArgb(220, 38, 38);
        _btnDownload.FillHover = Color.FromArgb(185, 28, 28);
        _btnDownload.Invalidate();
        _btnScan.Enabled = false;
        _progress.Value = 0;
        SetBusy(true, marquee: false);
        SetStatus($"Preparando o download de \"{r.DeviceName}\"...");

        var progress = new Progress<(long Done, long? Total)>(p =>
        {
            long? total = p.Total ?? (r.DownloadSize > 0 ? r.DownloadSize : null);
            if (total is > 0)
            {
                int pct = (int)Math.Min(100, p.Done * 100 / total.Value);
                _progress.Value = pct;
                SetStatus($"Baixando \"{r.DeviceName}\": {pct}%  ({FormatBytes(p.Done)} de {FormatBytes(total.Value)})");
            }
            else
            {
                SetStatus($"Baixando \"{r.DeviceName}\": {FormatBytes(p.Done)}");
            }
        });

        try
        {
            var path = await DriverDownloader.DownloadAsync(r, progress, _downloadCts.Token);
            SetStatus("Driver salvo em " + path);
            var installHint = path.EndsWith(".cab", StringComparison.OrdinalIgnoreCase)
                ? "\n\nEste é um pacote do Windows Update (.cab). Para instalar: extraia o arquivo e, no Gerenciador de " +
                  "Dispositivos, clique com o botão direito no dispositivo > Atualizar driver > Procurar no computador > " +
                  "escolha a pasta extraída. (Ou instale pelo próprio Windows Update.)"
                : "\n\nPara instalar, execute o arquivo baixado.";
            if (MessageBox.Show(this, $"Download concluído:\n{path}{installHint}\n\nAbrir a pasta Downloads?",
                    "Download concluído", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
        catch (NoDirectDownloadException ex)
        {
            SetStatus("Sem link direto para este driver.");
            if (MessageBox.Show(this,
                    "Não há link direto de download para este driver.\n\nDeseja abrir a página dele no navegador?",
                    "Baixar driver", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(ex.PageUrl) { UseShellExecute = true });
        }
        catch (OperationCanceledException)
        {
            SetStatus("Download cancelado.");
        }
        catch (Exception ex)
        {
            SetStatus("Falha no download: " + ex.Message);
            MessageBox.Show(this, "Falha no download:\n\n" + ex.Message, "Baixar driver", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _downloadCts.Dispose();
            _downloadCts = null;
            _btnDownload.Fill = Theme.Accent;
            _btnDownload.FillHover = Theme.AccentHover;
            _btnScan.Enabled = true;
            SetBusy(false);
            UpdateDownloadButton();
            _btnDownload.Invalidate();
        }
    }

    private static string FormatBytes(long b) =>
        b >= 1L << 30 ? $"{b / (double)(1L << 30):0.00} GB"
        : b >= 1L << 20 ? $"{b / (double)(1L << 20):0.0} MB"
        : $"{b / 1024.0:0} KB";

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_downloadCts != null &&
            MessageBox.Show(this, "Um download está em andamento. Deseja cancelar e sair?", "Buscador de Drivers",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.No)
        {
            e.Cancel = true;
            return;
        }
        _downloadCts?.Cancel();
        base.OnFormClosing(e);
    }

    // ───────────────────────────── Outras ações ─────────────────────────────

    private void ShowDetails()
    {
        var r = SelectedResult;
        if (r == null) return;
        var sb = new StringBuilder();
        sb.AppendLine($"Dispositivo: {r.DeviceName}");
        sb.AppendLine($"Categoria: {r.DeviceClass}");
        sb.AppendLine($"Fornecedor: {r.Provider}");
        sb.AppendLine($"Status: {Theme.StatusPill(r.Status).Label}");
        sb.AppendLine();
        sb.AppendLine($"Versão instalada: {r.InstalledVersion} ({FormatDate(r.InstalledDate)})");
        if (r.Status == DriverStatus.UpdateAvailable)
            sb.AppendLine($"Versão disponível: {r.AvailableVersion} ({FormatDate(r.AvailableDate)})");
        if (!string.IsNullOrEmpty(r.Note))
        {
            sb.AppendLine();
            sb.AppendLine(r.Note);
        }
        if (!string.IsNullOrEmpty(r.Url) && r.Status != DriverStatus.Old)
        {
            sb.AppendLine();
            sb.AppendLine("Deseja abrir a página do driver no site do fabricante?");
            if (MessageBox.Show(this, sb.ToString(), "Detalhes do driver", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(r.Url) { UseShellExecute = true });
            return;
        }
        MessageBox.Show(this, sb.ToString(), "Detalhes do driver", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Export()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Planilha CSV (*.csv)|*.csv",
            FileName = $"drivers_{Environment.MachineName}_{DateTime.Now:yyyy-MM-dd}.csv",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, ReportWriter.ToCsv(_results), new UTF8Encoding(true));
        SetStatus("Relatório salvo em " + dlg.FileName);
    }

    private static void OpenWindowsUpdate()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:windowsupdate-optionalupdates") { UseShellExecute = true });
        }
        catch
        {
            Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true });
        }
    }

    private static string FormatDate(DateTime? d) => ReportWriter.FormatDate(d);
}
