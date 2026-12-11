using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BuscadorDrivers;

/// <summary>
/// Consulta o catálogo do Windows Update (Windows Update Agent API, COM)
/// pelos drivers aplicáveis a este PC que ainda não estão instalados.
/// Só pesquisa: não baixa nem instala nada.
/// </summary>
public static partial class WindowsUpdateChecker
{
    public static List<AvailableDriver> SearchDriverUpdates()
    {
        var sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new InvalidOperationException("Windows Update Agent não está disponível neste sistema.");

        dynamic session = Activator.CreateInstance(sessionType)!;
        session.ClientApplicationID = "Buscador de Drivers";
        dynamic searcher = session.CreateUpdateSearcher();
        searcher.Online = true;

        dynamic searchResult;
        try
        {
            searchResult = searcher.Search("IsInstalled=0 and Type='Driver'");
        }
        catch (COMException ex)
        {
            throw new InvalidOperationException(
                $"Falha ao consultar o Windows Update (0x{ex.HResult:X8}). " +
                "Verifique a conexão com a internet e se o serviço Windows Update está ativo.", ex);
        }

        var list = new List<AvailableDriver>();
        dynamic updates = searchResult.Updates;
        int count = updates.Count;
        for (int i = 0; i < count; i++)
        {
            dynamic u = updates.Item(i);
            string title = SafeString(() => u.Title);
            DateTime? date = null;
            try { date = ((DateTime)u.DriverVerDate).Date; } catch { /* sem data */ }

            long size = 0;
            try { size = Convert.ToInt64(u.MaxDownloadSize); } catch { /* sem tamanho */ }

            list.Add(new AvailableDriver
            {
                UpdateId = SafeString(() => u.Identity.UpdateID),
                DownloadUrl = GetDownloadUrl(u),
                Size = size,
                Title = title,
                HardwareId = SafeString(() => u.DriverHardwareID),
                Model = SafeString(() => u.DriverModel),
                Manufacturer = SafeString(() => u.DriverManufacturer),
                Provider = SafeString(() => u.DriverProvider),
                DriverClass = SafeString(() => u.DriverClass),
                Version = ExtractVersion(title),
                Date = date,
            });
        }
        return list;
    }

    /// <summary>Link oficial (servidores da Microsoft) do pacote do driver, se o Windows Update informar.</summary>
    private static string GetDownloadUrl(dynamic update)
    {
        try
        {
            var url = FirstUrl(update.DownloadContents);
            if (url.Length > 0) return url;

            dynamic bundled = update.BundledUpdates;
            int n = bundled.Count;
            for (int i = 0; i < n; i++)
            {
                url = FirstUrl(bundled.Item(i).DownloadContents);
                if (url.Length > 0) return url;
            }
        }
        catch { /* sem link */ }
        return "";
    }

    private static string FirstUrl(dynamic contents)
    {
        int n = contents.Count;
        for (int i = 0; i < n; i++)
        {
            string? url = contents.Item(i).DownloadUrl;
            if (!string.IsNullOrEmpty(url)) return url;
        }
        return "";
    }

    private static string SafeString(Func<object?> getter)
    {
        try { return (getter() as string ?? "").Trim(); }
        catch { return ""; }
    }

    // Os títulos costumam terminar com a versão: "Intel - Display - 31.0.101.5186"
    private static string ExtractVersion(string title)
    {
        var m = VersionRegex().Match(title);
        return m.Success ? m.Value : "";
    }

    [GeneratedRegex(@"\d+(\.\d+){1,3}(?=\s*\)?\s*$)")]
    private static partial Regex VersionRegex();
}
