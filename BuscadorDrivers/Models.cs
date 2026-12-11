namespace BuscadorDrivers;

public enum DriverStatus
{
    UpToDate,
    UpdateAvailable,
    Old,
    /// <summary>Atualização para um dispositivo que não está conectado agora.</summary>
    Disconnected,
}

/// <summary>Driver instalado em um dispositivo do PC.</summary>
public sealed class InstalledDriver
{
    public string DeviceId { get; init; } = "";
    public string DeviceName { get; init; } = "";
    public string DeviceClass { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string Provider { get; init; } = "";
    public string Version { get; init; } = "";
    public DateTime? Date { get; init; }
    public string InfName { get; init; } = "";

    /// <summary>IDs de hardware e compatíveis do dispositivo (em maiúsculas).</summary>
    public HashSet<string> HardwareIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Trecho do ID de hardware usado para buscar no catálogo, ex.: "VEN_8086&amp;DEV_1E02".</summary>
    public string SearchKey
    {
        get
        {
            foreach (var id in HardwareIds)
            {
                var m = System.Text.RegularExpressions.Regex.Match(id,
                    @"(VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}|VID_[0-9A-F]{4}&PID_[0-9A-F]{4})",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success) return m.Value.ToUpperInvariant();
            }
            return "";
        }
    }

    public bool IsMicrosoftInbox =>
        Provider.Equals("Microsoft", StringComparison.OrdinalIgnoreCase)
        || InfName.StartsWith("machine.inf", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Driver oferecido pelo Windows Update e ainda não instalado.</summary>
public sealed class AvailableDriver
{
    public string Title { get; init; } = "";
    public string HardwareId { get; init; } = "";
    public string Model { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string Provider { get; init; } = "";
    public string DriverClass { get; init; } = "";
    public string Version { get; init; } = "";
    public DateTime? Date { get; init; }
    public string UpdateId { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public long Size { get; init; }
    /// <summary>Casou com algum dispositivo conectado (sendo mais nova ou não).</summary>
    public bool Matched { get; set; }
}

/// <summary>Uma linha do resultado final.</summary>
public sealed class ScanResult
{
    public string DeviceName { get; init; } = "";
    public string DeviceClass { get; init; } = "";
    public string Provider { get; init; } = "";
    public string InstalledVersion { get; init; } = "";
    public DateTime? InstalledDate { get; init; }
    public string AvailableVersion { get; init; } = "";
    public DateTime? AvailableDate { get; init; }
    public string Source { get; init; } = "";
    public DriverStatus Status { get; init; }
    public string Note { get; init; } = "";
    /// <summary>Página de download do fabricante, quando houver.</summary>
    public string Url { get; init; } = "";
    /// <summary>Link direto do arquivo do driver, quando houver.</summary>
    public string DownloadUrl { get; init; } = "";
    /// <summary>ID do Windows Update (o pacote é procurado no catálogo pelo título).</summary>
    public string UpdateId { get; init; } = "";
    /// <summary>ID do item no Catálogo do Microsoft Update.</summary>
    public string CatalogId { get; init; } = "";
    /// <summary>Nome sugerido para o arquivo baixado (sem extensão).</summary>
    public string DownloadName { get; init; } = "";
    public long DownloadSize { get; init; }

    public bool CanDownload =>
        DownloadUrl.Length > 0 || UpdateId.Length > 0 || CatalogId.Length > 0 || Url.Length > 0;
}
