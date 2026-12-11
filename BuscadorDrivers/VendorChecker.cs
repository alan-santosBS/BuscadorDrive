using System.Globalization;
using System.Management;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace BuscadorDrivers;

/// <summary>Resultado da consulta ao site do fabricante de uma placa de vídeo.</summary>
public sealed class VendorCheck
{
    public string PnpDeviceId { get; init; } = "";
    public string GpuName { get; init; } = "";
    public string Vendor { get; init; } = "";
    /// <summary>Versão instalada no formato do fabricante (ex.: 582.78 ou 24.3.1).</summary>
    public string InstalledVersion { get; set; } = "";
    public string LatestVersion { get; set; } = "";
    public DateTime? LatestDate { get; set; }
    public string Url { get; set; } = "";
    /// <summary>Link direto do instalador.</summary>
    public string DownloadUrl { get; set; } = "";
    public string Note { get; set; } = "";
    public string? Error { get; set; }

    public bool IsNewer =>
        Error == null
        && Version.TryParse(Pad(LatestVersion), out var latest)
        && Version.TryParse(Pad(InstalledVersion), out var installed)
        && latest > installed;

    private static string Pad(string v) => v.Contains('.') ? v : v + ".0";
}

/// <summary>
/// Consulta diretamente os sites da NVIDIA e da AMD pela versão mais recente do driver de vídeo.
/// (A Intel bloqueia consultas automáticas; para Intel vale o Windows Update.)
/// </summary>
public static partial class VendorChecker
{
    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BuscadorDrivers/1.0");
        return c;
    }

    public static async Task<List<VendorCheck>> CheckGraphicsAsync()
    {
        var results = new List<VendorCheck>();
        foreach (var (name, pnpId, driverVersion) in GetVideoControllers())
        {
            if (pnpId.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase))
                results.Add(await SafeAsync(() => CheckNvidiaAsync(name, pnpId, driverVersion), name, pnpId, "NVIDIA"));
            else if (pnpId.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase))
                results.Add(await SafeAsync(() => CheckAmdAsync(name, pnpId), name, pnpId, "AMD"));
        }
        return results;
    }

    private static async Task<VendorCheck> SafeAsync(Func<Task<VendorCheck>> check, string name, string pnpId, string vendor)
    {
        try { return await check(); }
        catch (Exception ex)
        {
            return new VendorCheck { GpuName = name, PnpDeviceId = pnpId, Vendor = vendor, Error = ex.Message };
        }
    }

    private static List<(string Name, string PnpId, string DriverVersion)> GetVideoControllers()
    {
        var list = new List<(string, string, string)>();
        using var searcher = new ManagementObjectSearcher("SELECT Name, PNPDeviceID, DriverVersion FROM Win32_VideoController");
        foreach (ManagementObject mo in searcher.Get())
        {
            using (mo)
            {
                var pnp = mo["PNPDeviceID"] as string;
                if (string.IsNullOrEmpty(pnp) || !pnp.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(((mo["Name"] as string ?? "").Trim(), pnp, (mo["DriverVersion"] as string ?? "").Trim()));
            }
        }
        return list;
    }

    // ───────────────────────────── NVIDIA ─────────────────────────────

    private static async Task<VendorCheck> CheckNvidiaAsync(string name, string pnpId, string windowsVersion)
    {
        var check = new VendorCheck
        {
            GpuName = name,
            PnpDeviceId = pnpId,
            Vendor = "NVIDIA",
            InstalledVersion = NvidiaVersionFromWindows(windowsVersion),
        };

        // 1) Descobrir os códigos do produto (pfid) e da série (psid) no catálogo da NVIDIA
        var seriesXml = XDocument.Parse(await Http.GetStringAsync("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=2"));
        var productsXml = XDocument.Parse(await Http.GetStringAsync("https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3"));

        var notebookSeries = seriesXml.Descendants("LookupValue")
            .Where(v => ((string?)v.Element("Name") ?? "").Contains("Notebook", StringComparison.OrdinalIgnoreCase))
            .Select(v => (string?)v.Element("Value") ?? "")
            .ToHashSet();

        var wanted = NormalizeNvidiaName(name);
        var candidates = productsXml.Descendants("LookupValue")
            .Where(v => NormalizeNvidiaName((string?)v.Element("Name") ?? "") == wanted)
            .Select(v => (Psid: (string?)v.Attribute("ParentID") ?? "", Pfid: (string?)v.Element("Value") ?? ""))
            .ToList();

        if (candidates.Count == 0 && wanted.EndsWith(" laptop gpu"))
        {
            var shortName = wanted[..^" laptop gpu".Length];
            candidates = productsXml.Descendants("LookupValue")
                .Where(v => NormalizeNvidiaName((string?)v.Element("Name") ?? "") == shortName)
                .Select(v => (Psid: (string?)v.Attribute("ParentID") ?? "", Pfid: (string?)v.Element("Value") ?? ""))
                .ToList();
        }
        if (candidates.Count == 0)
            throw new InvalidOperationException($"Modelo \"{name}\" não encontrado no catálogo da NVIDIA.");

        bool laptop = IsLaptop() || wanted.Contains("laptop");
        var pick = candidates.FirstOrDefault(c => notebookSeries.Contains(c.Psid) == laptop);
        if (pick == default) pick = candidates[0];

        // 2) Pedir o driver mais recente (Game Ready, DCH, WHQL) para esse produto
        int osId = Environment.OSVersion.Version.Build >= 22000 ? 135 : 57; // Windows 11 / Windows 10 64-bit
        var url = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php" +
                  $"?func=DriverManualLookup&psid={pick.Psid}&pfid={pick.Pfid}&osID={osId}" +
                  "&languageCode=1033&isWHQL=1&dch=1&upCRD=0&sort1=0&numberOfResults=1";
        using var json = JsonDocument.Parse(await Http.GetStringAsync(url));
        var info = json.RootElement.GetProperty("IDS")[0].GetProperty("downloadInfo");

        check.LatestVersion = info.GetProperty("Version").GetString() ?? "";
        check.Url = info.TryGetProperty("DetailsURL", out var d) ? d.GetString() ?? "" : "";
        check.DownloadUrl = info.TryGetProperty("DownloadURL", out var dl) ? dl.GetString() ?? "" : "";
        check.Note = Uri.UnescapeDataString(info.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "");
        if (info.TryGetProperty("ReleaseDateTime", out var rd) &&
            DateTime.TryParseExact(rd.GetString(), "ddd MMM d, yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            check.LatestDate = date;

        return check;
    }

    /// <summary>"NVIDIA GeForce GTX 1050 Ti" → "geforce gtx 1050 ti"</summary>
    private static string NormalizeNvidiaName(string name)
    {
        var n = name.Trim().ToLowerInvariant();
        if (n.StartsWith("nvidia ")) n = n[7..];
        return Regex.Replace(n, @"\s+", " ");
    }

    /// <summary>Versão do Windows 32.0.15.8278 → versão NVIDIA 582.78 (últimos 5 dígitos).</summary>
    public static string NvidiaVersionFromWindows(string windowsVersion)
    {
        var parts = windowsVersion.Split('.');
        if (parts.Length < 4) return windowsVersion;
        var digits = parts[2] + parts[3].PadLeft(4, '0');
        if (digits.Length < 5) return windowsVersion;
        var last5 = digits[^5..];
        return $"{int.Parse(last5[..3])}.{last5[3..]}";
    }

    private static bool IsLaptop()
    {
        try
        {
            using var s = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure");
            foreach (ManagementObject mo in s.Get())
                using (mo)
                    if (mo["ChassisTypes"] is ushort[] types &&
                        types.Any(t => t is 8 or 9 or 10 or 11 or 12 or 14 or 18 or 21 or 30 or 31 or 32))
                        return true;
        }
        catch { /* assume desktop */ }
        return false;
    }

    // ───────────────────────────── AMD ─────────────────────────────

    private static async Task<VendorCheck> CheckAmdAsync(string name, string pnpId)
    {
        var check = new VendorCheck
        {
            GpuName = name,
            PnpDeviceId = pnpId,
            Vendor = "AMD",
            InstalledVersion = GetAmdSoftwareVersion(pnpId) ?? "",
            Url = "https://www.amd.com/en/support/download/drivers.html",
            Note = "Placas antigas (RX 400/500, Vega) podem usar um ramo de manutenção: confirme no site da AMD.",
        };

        var html = await Http.GetStringAsync("https://www.amd.com/en/support/download/drivers.html");
        var m = AmdVersionRegex().Match(html);
        if (!m.Success) throw new InvalidOperationException("Não foi possível ler a versão mais recente no site da AMD.");
        check.LatestVersion = m.Groups[1].Value;
        var link = AmdLinkRegex().Match(html);
        if (link.Success) check.DownloadUrl = link.Value;

        if (string.IsNullOrEmpty(check.InstalledVersion))
            check.Error = "Versão do AMD Software (Adrenalin) instalada não identificada.";
        return check;
    }

    [GeneratedRegex(@"amd-software-adrenalin-edition-(\d+\.\d+\.\d+)[^""']*\.exe")]
    private static partial Regex AmdVersionRegex();

    [GeneratedRegex(@"https://drivers\.amd\.com/[^""'\s]*amd-software-adrenalin-edition-[^""'\s]*\.exe")]
    private static partial Regex AmdLinkRegex();

    /// <summary>Lê "RadeonSoftwareVersion" (ex.: 24.3.1) da chave de registro do adaptador de vídeo.</summary>
    private static string? GetAmdSoftwareVersion(string pnpId)
    {
        const string classKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        using var root = Registry.LocalMachine.OpenSubKey(classKey);
        if (root == null) return null;
        string? fallback = null;
        foreach (var sub in root.GetSubKeyNames())
        {
            try
            {
                using var k = root.OpenSubKey(sub);
                if (k?.GetValue("RadeonSoftwareVersion") is not string ver) continue;
                var matching = k.GetValue("MatchingDeviceId") as string ?? "";
                if (matching.Length > 0 && pnpId.StartsWith(matching, StringComparison.OrdinalIgnoreCase)) return ver;
                fallback ??= ver;
            }
            catch { /* chave sem permissão de leitura */ }
        }
        return fallback;
    }
}
