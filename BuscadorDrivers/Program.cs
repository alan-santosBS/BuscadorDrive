namespace BuscadorDrivers;

static class Program
{
    /// <summary>
    /// Uso normal: abre a janela.
    /// Uso por linha de comando: BuscadorDrivers.exe --relatorio caminho.csv
    /// (faz a varredura sem janela e salva o resultado em CSV).
    /// </summary>
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0].Equals("--relatorio", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var installed = DriverInventory.GetInstalledDrivers();
                List<AvailableDriver>? available = null;
                string wuInfo;
                try
                {
                    available = WindowsUpdateChecker.SearchDriverUpdates();
                    wuInfo = $"Windows Update: {available.Count} driver(s) oferecido(s), " +
                             $"{available.Count(a => a.DownloadUrl.Length > 0)} com link direto";
                }
                catch (Exception ex) { wuInfo = "Windows Update indisponível: " + ex.Message; }

                List<VendorCheck>? vendorChecks = null;
                try
                {
                    vendorChecks = VendorChecker.CheckGraphicsAsync().GetAwaiter().GetResult();
                    wuInfo += " | Fabricantes: " + string.Join(", ", vendorChecks.Select(v =>
                        v.Error == null ? $"{v.GpuName} instalado {v.InstalledVersion}, mais recente {v.LatestVersion}"
                                        : $"{v.GpuName} erro: {v.Error}"));
                }
                catch (Exception ex) { wuInfo += " | Fabricantes indisponíveis: " + ex.Message; }

                var catalogUpdates = DriverAnalyzer.SearchCatalogForOldDriversAsync(installed).GetAwaiter().GetResult();
                wuInfo += $" | Catálogo: {catalogUpdates.Count} driver(s) antigo(s) com versão mais nova";

                var results = DriverAnalyzer.Analyze(installed, available, vendorChecks, catalogUpdates);
                var csv = ReportWriter.ToCsv(results, wuInfo);

                // Diagnóstico opcional dos links de download (só consulta o cabeçalho, não baixa nada)
                if (Environment.GetEnvironmentVariable("BUSCADOR_VERIFICAR_LINKS") == "1")
                {
                    var sb = new System.Text.StringBuilder(csv).AppendLine().AppendLine("# Verificação de links:");
                    using var http = new System.Net.Http.HttpClient();
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("BuscadorDrivers/1.2");
                    foreach (var r in results.Where(x => x.Status is DriverStatus.UpdateAvailable or DriverStatus.Disconnected))
                    {
                        var urls = DriverDownloader.ResolveCandidatesAsync(r).GetAwaiter().GetResult();
                        if (urls.Count == 0) { sb.AppendLine($"# {r.DeviceName}: sem link direto -> {DriverDownloader.FallbackPage(r)}"); continue; }
                        using var req = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Head, urls[0]);
                        using var resp = http.Send(req);
                        sb.AppendLine($"# {r.DeviceName}: HTTP {(int)resp.StatusCode}, {resp.Content.Headers.ContentLength} bytes, {urls[0]}");
                    }
                    csv = sb.ToString();
                }
                File.WriteAllText(args[1], csv, new System.Text.UTF8Encoding(true));
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(args[1], "ERRO: " + ex);
                return 1;
            }
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}
