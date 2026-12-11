using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BuscadorDrivers;

/// <summary>Não existe link direto: só é possível abrir uma página no navegador.</summary>
public sealed class NoDirectDownloadException(string pageUrl) : Exception("Sem link direto para download.")
{
    public string PageUrl { get; } = pageUrl;
}

/// <summary>Baixa o arquivo do driver para a pasta Downloads do usuário.</summary>
public static partial class DriverDownloader
{
    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("BuscadorDrivers/1.1");
        return c;
    }

    /// <summary>Baixa o driver e devolve o caminho completo do arquivo salvo.</summary>
    public static async Task<string> DownloadAsync(
        ScanResult r, IProgress<(long Done, long? Total)> progress, CancellationToken ct)
    {
        var fallbackPage = FallbackPage(r);
        var candidates = await ResolveCandidatesAsync(r, ct);
        if (candidates.Count == 0)
        {
            if (fallbackPage.Length > 0) throw new NoDirectDownloadException(fallbackPage);
            throw new InvalidOperationException("Não há link de download para este driver.");
        }

        HttpResponseMessage? resp = null;
        string url = "";
        foreach (var candidate in candidates)
        {
            resp?.Dispose();
            url = candidate;
            resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (resp.IsSuccessStatusCode) break;
        }
        using var _ = resp;
        if (!resp!.IsSuccessStatusCode)
        {
            if (fallbackPage.Length > 0) throw new NoDirectDownloadException(fallbackPage);
            resp.EnsureSuccessStatusCode();
        }

        var fileName = ChooseFileName(r, resp, url);
        var path = UniquePath(Path.Combine(GetDownloadsFolder(), fileName));
        var partial = path + ".part";
        long? total = resp.Content.Headers.ContentLength;

        try
        {
            await using (var src = await resp.Content.ReadAsStreamAsync(ct))
            await using (var dst = File.Create(partial))
            {
                var buffer = new byte[81920];
                long done = 0;
                int read;
                var lastReport = DateTime.MinValue;
                while ((read = await src.ReadAsync(buffer, ct)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                    done += read;
                    if ((DateTime.Now - lastReport).TotalMilliseconds > 150)
                    {
                        progress.Report((done, total));
                        lastReport = DateTime.Now;
                    }
                }
                progress.Report((done, total));
            }
            File.Move(partial, path);
            return path;
        }
        catch
        {
            try { File.Delete(partial); } catch { /* ignora */ }
            throw;
        }
    }

    /// <summary>Página para abrir no navegador caso não haja arquivo para baixar.</summary>
    public static string FallbackPage(ScanResult r) =>
        !string.IsNullOrEmpty(r.Url) ? r.Url
        : !string.IsNullOrEmpty(r.DownloadName) ? CatalogClient.SearchPageUrl(r.DownloadName)
        : "";

    /// <summary>Links candidatos para o arquivo do driver, do mais confiável para o menos.</summary>
    public static async Task<List<string>> ResolveCandidatesAsync(ScanResult r, CancellationToken ct = default)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrEmpty(r.CatalogId))
        {
            // Item do catálogo: gera um link novo na hora
            if (await CatalogClient.GetDownloadUrlAsync(r.CatalogId, ct) is { } u) candidates.Add(u);
        }
        else if (!string.IsNullOrEmpty(r.UpdateId) && !string.IsNullOrEmpty(r.DownloadName))
        {
            // Item do Windows Update: o link guardado pelo Windows expira, então procura o mesmo pacote no catálogo
            try
            {
                if (await CatalogClient.FindByTitleAsync(r.DownloadName, r.DownloadSize, ct) is { } entry &&
                    await CatalogClient.GetDownloadUrlAsync(entry.Id, ct) is { } u)
                    candidates.Add(u);
            }
            catch (OperationCanceledException) { throw; }
            catch { /* catálogo indisponível: tenta o link do Windows Update */ }
        }
        if (!string.IsNullOrEmpty(r.DownloadUrl)) candidates.Add(r.DownloadUrl);
        return candidates;
    }

    private static string ChooseFileName(ScanResult r, HttpResponseMessage resp, string url)
    {
        // 1) Nome informado pelo servidor
        var cd = resp.Content.Headers.ContentDisposition;
        var name = (cd?.FileNameStar ?? cd?.FileName)?.Trim('"');

        // 2) Pacotes da Microsoft (catálogo/Windows Update): o link termina com um código; usa o título + extensão
        var host = new Uri(url).Host;
        if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(r.DownloadName) &&
            (host.EndsWith("windowsupdate.com", StringComparison.OrdinalIgnoreCase) ||
             host.EndsWith("microsoft.com", StringComparison.OrdinalIgnoreCase)))
        {
            var ext = Path.GetExtension(new Uri(url).AbsolutePath);
            name = r.DownloadName + (string.IsNullOrEmpty(ext) ? ".cab" : ext);
        }

        // 3) Nome no próprio link (ex.: ...-win11-64bit-international-dch-whql.exe)
        if (string.IsNullOrEmpty(name))
        {
            var last = Uri.UnescapeDataString(new Uri(url).Segments.LastOrDefault() ?? "");
            if (Path.HasExtension(last) && last.Length < 150) name = last;
        }

        // 4) Sem nome nenhum: usa o título do driver + .cab
        if (string.IsNullOrEmpty(name))
            name = (string.IsNullOrEmpty(r.DownloadName) ? r.DeviceName : r.DownloadName) + ".cab";

        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Length > 150 ? name[..140] + Path.GetExtension(name) : name;
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(p)) return p;
        }
    }

    // ── Pasta Downloads real do usuário (pode ter sido movida para outro disco) ──

    private static readonly Guid DownloadsFolderId = new("374DE290-123F-4565-9164-39C4925E467B");

    [LibraryImport("shell32.dll")]
    private static partial int SHGetKnownFolderPath(in Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

    public static string GetDownloadsFolder()
    {
        if (SHGetKnownFolderPath(DownloadsFolderId, 0, IntPtr.Zero, out var ptr) == 0)
        {
            try { return Marshal.PtrToStringUni(ptr)!; }
            finally { Marshal.FreeCoTaskMem(ptr); }
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }
}
