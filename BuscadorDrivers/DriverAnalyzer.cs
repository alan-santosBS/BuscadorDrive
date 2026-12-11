namespace BuscadorDrivers;

/// <summary>Cruza os drivers instalados com os oferecidos pelo Windows Update.</summary>
public static class DriverAnalyzer
{
    /// <summary>Drivers de terceiros mais velhos que isto são marcados como "antigos".</summary>
    public const int OldDriverYears = 3;

    /// <summary>Drivers de terceiros com data antiga: candidatos à busca no Catálogo do Microsoft Update.</summary>
    public static bool IsOld(InstalledDriver drv) =>
        !drv.IsMicrosoftInbox && drv.Date is { } d && d < DateTime.Today.AddYears(-OldDriverYears);

    /// <summary>Busca no catálogo versões mais novas para os drivers antigos (até 4 consultas ao mesmo tempo).</summary>
    public static async Task<Dictionary<string, CatalogEntry>> SearchCatalogForOldDriversAsync(List<InstalledDriver> installed)
    {
        var found = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
        using var gate = new SemaphoreSlim(4);
        var tasks = installed.Where(IsOld).Select(async drv =>
        {
            await gate.WaitAsync();
            try
            {
                var entry = await CatalogClient.FindNewerDriverAsync(drv);
                if (entry != null) lock (found) found[drv.DeviceId] = entry;
            }
            catch { /* catálogo fora do ar: segue sem ele */ }
            finally { gate.Release(); }
        });
        await Task.WhenAll(tasks);
        return found;
    }

    public static List<ScanResult> Analyze(
        List<InstalledDriver> installed,
        List<AvailableDriver>? available,
        List<VendorCheck>? vendorChecks = null,
        Dictionary<string, CatalogEntry>? catalogUpdates = null)
    {
        var results = new List<ScanResult>();

        foreach (var drv in installed)
        {
            var vc = vendorChecks?.FirstOrDefault(v => v.PnpDeviceId.Equals(drv.DeviceId, StringComparison.OrdinalIgnoreCase));

            // Placa de vídeo verificada no site do fabricante: essa é a fonte mais atual
            if (vc is { Error: null })
            {
                if (available != null)
                    foreach (var upd in available)
                        if (!string.IsNullOrEmpty(upd.HardwareId) && drv.HardwareIds.Contains(upd.HardwareId))
                            upd.Matched = true;

                bool newer = vc.IsNewer;
                results.Add(new ScanResult
                {
                    DeviceName = drv.DeviceName,
                    DeviceClass = drv.DeviceClass,
                    Provider = drv.Provider,
                    InstalledVersion = $"{vc.InstalledVersion} ({drv.Version})",
                    InstalledDate = drv.Date,
                    AvailableVersion = vc.LatestVersion,
                    AvailableDate = vc.LatestDate,
                    Source = "Site " + vc.Vendor,
                    Status = newer ? DriverStatus.UpdateAvailable : DriverStatus.UpToDate,
                    Note = newer
                        ? $"{vc.Vendor} {vc.LatestVersion} disponível no site do fabricante. {vc.Note}".Trim()
                        : $"Confirmado no site da {vc.Vendor}: {vc.LatestVersion} é a versão mais recente. {vc.Note}".Trim(),
                    Url = vc.Url,
                    DownloadUrl = vc.DownloadUrl,
                    DownloadName = $"{vc.Vendor}_{vc.LatestVersion}",
                });
                continue;
            }
            string vendorError = vc?.Error is { } err ? $" (Site {vc.Vendor}: {err})" : "";

            AvailableDriver? best = null;
            if (available != null)
            {
                foreach (var upd in available)
                {
                    if (string.IsNullOrEmpty(upd.HardwareId) || !drv.HardwareIds.Contains(upd.HardwareId)) continue;
                    upd.Matched = true;
                    if (!IsNewer(upd, drv)) continue;
                    if (best == null || (upd.Date ?? DateTime.MinValue) > (best.Date ?? DateTime.MinValue))
                        best = upd;
                }
            }

            if (best != null)
            {
                results.Add(new ScanResult
                {
                    DeviceName = drv.DeviceName,
                    DeviceClass = drv.DeviceClass,
                    Provider = drv.Provider,
                    InstalledVersion = drv.Version,
                    InstalledDate = drv.Date,
                    AvailableVersion = best.Version,
                    AvailableDate = best.Date,
                    Source = "Windows Update",
                    Status = DriverStatus.UpdateAvailable,
                    Note = best.Title + vendorError,
                    DownloadUrl = best.DownloadUrl,
                    UpdateId = best.UpdateId,
                    DownloadName = best.Title,
                    DownloadSize = best.Size,
                });
            }
            else if (catalogUpdates != null && catalogUpdates.TryGetValue(drv.DeviceId, out var cat))
            {
                results.Add(new ScanResult
                {
                    DeviceName = drv.DeviceName,
                    DeviceClass = drv.DeviceClass,
                    Provider = drv.Provider,
                    InstalledVersion = drv.Version,
                    InstalledDate = drv.Date,
                    AvailableVersion = cat.Version,
                    AvailableDate = cat.Date,
                    Source = "Catálogo Microsoft",
                    Status = DriverStatus.UpdateAvailable,
                    Note = $"{cat.Title}. Publicado pelo fabricante no Catálogo do Microsoft Update " +
                           $"(compatível com: {cat.Products}).{vendorError}",
                    CatalogId = cat.Id,
                    DownloadName = cat.Title,
                    DownloadSize = cat.Size,
                });
            }
            else if (IsOld(drv))
            {
                results.Add(new ScanResult
                {
                    DeviceName = drv.DeviceName,
                    DeviceClass = drv.DeviceClass,
                    Provider = drv.Provider,
                    InstalledVersion = drv.Version,
                    InstalledDate = drv.Date,
                    Source = "Sem versão nova",
                    Status = DriverStatus.Old,
                    Note = $"Driver com mais de {OldDriverYears} anos e nenhuma versão mais nova encontrada no Windows Update " +
                           $"nem no Catálogo da Microsoft: provavelmente já é a versão final do fabricante ({drv.Manufacturer}).{vendorError}",
                    // Sem arquivo para baixar: o botão abre a busca do catálogo para este hardware
                    Url = drv.SearchKey.Length > 0 ? CatalogClient.SearchPageUrl(drv.SearchKey) : "",
                });
            }
            else
            {
                results.Add(new ScanResult
                {
                    DeviceName = drv.DeviceName,
                    DeviceClass = drv.DeviceClass,
                    Provider = drv.Provider,
                    InstalledVersion = drv.Version,
                    InstalledDate = drv.Date,
                    Status = DriverStatus.UpToDate,
                    Note = vendorError.Trim(),
                });
            }
        }

        // Atualizações do Windows Update para dispositivos que não estão conectados agora
        // (ex.: celular ligado no USB algum dia, placa desativada)
        if (available != null)
        {
            foreach (var upd in available.Where(u => !u.Matched))
            {
                results.Add(new ScanResult
                {
                    DeviceName = string.IsNullOrEmpty(upd.Model) ? upd.Title : upd.Model,
                    DeviceClass = upd.DriverClass,
                    Provider = upd.Provider,
                    AvailableVersion = upd.Version,
                    AvailableDate = upd.Date,
                    Source = "Windows Update",
                    Status = DriverStatus.Disconnected,
                    Note = "Dispositivo não conectado agora. " + upd.Title,
                    DownloadUrl = upd.DownloadUrl,
                    UpdateId = upd.UpdateId,
                    DownloadName = upd.Title,
                    DownloadSize = upd.Size,
                });
            }
        }

        return results
            .OrderBy(r => r.Status switch { DriverStatus.UpdateAvailable => 0, DriverStatus.Old => 1, DriverStatus.Disconnected => 3, _ => 2 })
            .ThenBy(r => r.DeviceClass, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(r => r.DeviceName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static bool IsNewer(AvailableDriver upd, InstalledDriver drv)
    {
        if (Version.TryParse(upd.Version, out var vNew) && Version.TryParse(drv.Version, out var vOld))
        {
            if (vNew > vOld) return true;
            if (vNew == vOld) return false;
        }
        if (upd.Date is { } dNew && drv.Date is { } dOld) return dNew > dOld;
        // Sem como comparar: o Windows Update só oferece o que considera melhor para o dispositivo
        return string.IsNullOrEmpty(upd.Version) && upd.Date == null;
    }
}
