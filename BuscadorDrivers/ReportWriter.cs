using System.Text;

namespace BuscadorDrivers;

public static class ReportWriter
{
    public static string StatusText(DriverStatus s) => s switch
    {
        DriverStatus.UpdateAvailable => "⬆️ Atualização disponível",
        DriverStatus.Old => "⚠️ Driver antigo",
        DriverStatus.Disconnected => "🔌 Desconectado",
        _ => "✅ Atualizado",
    };

    public static string FormatDate(DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "";

    public static string ToCsv(IEnumerable<ScanResult> results, string? header = null)
    {
        var sb = new StringBuilder();
        if (header != null) sb.AppendLine("# " + header);
        sb.AppendLine("Status;Dispositivo;Categoria;Fornecedor;Versão instalada;Data instalada;Versão disponível;Data disponível;Fonte;Observação");
        foreach (var r in results)
        {
            sb.AppendLine(string.Join(";", new[]
            {
                StatusText(r.Status), r.DeviceName, r.DeviceClass, r.Provider, r.InstalledVersion,
                FormatDate(r.InstalledDate), r.AvailableVersion, FormatDate(r.AvailableDate), r.Source, r.Note,
            }.Select(Csv)));
        }
        return sb.ToString();
    }

    private static string Csv(string s) =>
        s.Contains(';') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
