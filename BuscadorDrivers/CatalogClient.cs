using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace BuscadorDrivers;

/// <summary>Uma linha de resultado do Catálogo do Microsoft Update.</summary>
public sealed class CatalogEntry
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Products { get; init; } = "";
    public DateTime? Date { get; init; }
    public string Version { get; init; } = "";
    public long Size { get; init; }
}

/// <summary>
/// Consulta o Catálogo do Microsoft Update (catalog.update.microsoft.com), o repositório público
/// de drivers que os fabricantes publicam para o Windows Update. Também gera links de download
/// sempre válidos (os links guardados pelo Windows Update expiram).
/// </summary>
public static partial class CatalogClient
{
    private const string BaseUrl = "https://www.catalog.update.microsoft.com/";
    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BuscadorDrivers/1.2");
        return c;
    }

    public static string SearchPageUrl(string query) => BaseUrl + "Search.aspx?q=" + Uri.EscapeDataString(query);

    public static async Task<List<CatalogEntry>> SearchAsync(string query, CancellationToken ct = default)
    {
        var html = await Http.GetStringAsync(SearchPageUrl(query), ct);
        var list = new List<CatalogEntry>();
        foreach (Match row in RowRegex().Matches(html))
        {
            var cells = new string[8];
            foreach (Match cell in CellRegex().Matches(row.Groups[2].Value))
            {
                int idx = cell.Groups[1].Value[0] - '0';
                if (idx is >= 0 and < 8) cells[idx] = Clean(cell.Groups[2].Value);
            }
            var title = cells[1] ?? "";
            var version = cells[5] is { } v && VersionRegex().IsMatch(v) ? v : LastVersion(title);
            DateTime? date = DateTime.TryParse(cells[4], CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var d) ? d : null;
            long size = 0;
            var sz = OriginalSizeRegex().Match(row.Groups[2].Value);
            if (sz.Success) long.TryParse(sz.Groups[1].Value, out size);

            list.Add(new CatalogEntry
            {
                Id = row.Groups[1].Value,
                Title = title,
                Products = cells[2] ?? "",
                Date = date,
                Version = version,
                Size = size,
            });
        }
        return list;
    }

    /// <summary>Gera o link de download (sempre atual) de um item do catálogo.</summary>
    public static async Task<string?> GetDownloadUrlAsync(string catalogId, CancellationToken ct = default)
    {
        var json = $"[{{\"size\":0,\"languages\":\"\",\"uidInfo\":\"{catalogId}\",\"updateID\":\"{catalogId}\"}}]";
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["updateIDs"] = json });
        using var resp = await Http.PostAsync(BaseUrl + "DownloadDialog.aspx", content, ct);
        var html = await resp.Content.ReadAsStringAsync(ct);
        var m = DownloadUrlRegex().Match(html);
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>
    /// Procura o item do catálogo com exatamente este título (ex.: atualização do Windows Update).
    /// Vários pacotes podem ter o mesmo título (x64, ARM64, versões do Windows): quando o tamanho
    /// informado pelo Windows Update é conhecido, escolhe o pacote de tamanho mais próximo.
    /// </summary>
    public static async Task<CatalogEntry?> FindByTitleAsync(string title, long expectedSize = 0, CancellationToken ct = default)
    {
        var matches = (await SearchAsync(title, ct))
            .Where(r => r.Title.Equals(title, StringComparison.OrdinalIgnoreCase))
            .Where(r => SupportsThisWindows(r.Products) || r.Products.Length == 0)
            .ToList();
        if (matches.Count == 0) return null;
        return expectedSize > 0
            ? matches.MinBy(r => Math.Abs(r.Size - expectedSize))
            : matches[0];
    }

    /// <summary>Procura no catálogo um driver mais novo que o instalado, para o mesmo hardware e fabricante.</summary>
    public static async Task<CatalogEntry?> FindNewerDriverAsync(InstalledDriver drv, CancellationToken ct = default)
    {
        var key = drv.SearchKey;
        if (string.IsNullOrEmpty(key) || !Version.TryParse(drv.Version, out var installed)) return null;

        var vendorWords = new[] { drv.Manufacturer, drv.Provider }
            .Select(s => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "")
            .Where(w => w.Length >= 3)
            .Select(w => w.Trim(',', '.', '(', ')'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var results = await SearchAsync(key, ct);
        return results
            .Where(r => SupportsThisWindows(r.Products))
            .Where(r => vendorWords.Any(w => r.Title.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .Where(r => Version.TryParse(r.Version, out var v) && v > installed)
            .OrderByDescending(r => Version.Parse(r.Version))
            .ThenByDescending(r => r.Date)
            .FirstOrDefault();
    }

    /// <summary>Descarta pacotes só para Windows 7/8/8.1 ou Server.</summary>
    private static bool SupportsThisWindows(string products) =>
        products.Contains("Windows 10", StringComparison.OrdinalIgnoreCase)
        || products.Contains("Windows 11", StringComparison.OrdinalIgnoreCase)
        || products.Contains("Windows - Client", StringComparison.OrdinalIgnoreCase)
        || products.Contains("and later", StringComparison.OrdinalIgnoreCase);

    private static string Clean(string html) =>
        WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html, "<[^>]+>", " "), @"\s+", " ")).Trim();

    private static string LastVersion(string title)
    {
        var all = VersionRegex().Matches(title);
        return all.Count > 0 ? all[^1].Value : "";
    }

    [GeneratedRegex(@"<tr id=""([0-9a-f\-]{36})_R\d+"">(.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex RowRegex();

    [GeneratedRegex(@"_C(\d)_R\d+"">(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex CellRegex();

    [GeneratedRegex(@"_originalSize"">(\d+)<")]
    private static partial Regex OriginalSizeRegex();

    [GeneratedRegex(@"\b\d+\.\d+\.\d+\.\d+\b")]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"\.url\s*=\s*'([^']+)'")]
    private static partial Regex DownloadUrlRegex();
}
