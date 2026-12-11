using System.Management;

namespace BuscadorDrivers;

/// <summary>Lê os drivers instalados no PC via WMI.</summary>
public static class DriverInventory
{
    public static List<InstalledDriver> GetInstalledDrivers()
    {
        // 1) IDs de hardware/compatíveis de cada dispositivo (Win32_PnPEntity)
        var idsByDevice = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        using (var searcher = new ManagementObjectSearcher(
                   "SELECT PNPDeviceID, HardwareID, CompatibleID FROM Win32_PnPEntity"))
        {
            foreach (ManagementObject mo in searcher.Get())
            {
                using (mo)
                {
                    var pnpId = mo["PNPDeviceID"] as string;
                    if (string.IsNullOrEmpty(pnpId)) continue;
                    var list = new List<string>();
                    if (mo["HardwareID"] is string[] hw) list.AddRange(hw);
                    if (mo["CompatibleID"] is string[] comp) list.AddRange(comp);
                    idsByDevice[pnpId] = list;
                }
            }
        }

        // 2) Drivers assinados instalados (Win32_PnPSignedDriver)
        var result = new List<InstalledDriver>();
        using (var searcher = new ManagementObjectSearcher(
                   "SELECT DeviceID, DeviceName, DeviceClass, Manufacturer, DriverProviderName, " +
                   "DriverVersion, DriverDate, InfName, HardWareID FROM Win32_PnPSignedDriver"))
        {
            foreach (ManagementObject mo in searcher.Get())
            {
                using (mo)
                {
                    var name = mo["DeviceName"] as string;
                    var version = mo["DriverVersion"] as string;
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version)) continue;

                    var deviceId = mo["DeviceID"] as string ?? "";
                    // Win32_PnPEntity só lista dispositivos conectados: ignora os que não estão presentes
                    if (!idsByDevice.TryGetValue(deviceId, out var ids)) continue;

                    var driver = new InstalledDriver
                    {
                        DeviceId = deviceId,
                        DeviceName = FriendlyName(name.Trim()),
                        DeviceClass = (mo["DeviceClass"] as string ?? "").Trim(),
                        Manufacturer = (mo["Manufacturer"] as string ?? "").Trim(),
                        Provider = (mo["DriverProviderName"] as string ?? "").Trim(),
                        Version = version.Trim(),
                        Date = ParseWmiDate(mo["DriverDate"] as string),
                        InfName = (mo["InfName"] as string ?? "").Trim(),
                    };

                    if (mo["HardWareID"] is string hwId && hwId.Length > 0)
                        driver.HardwareIds.Add(hwId);
                    foreach (var id in ids) driver.HardwareIds.Add(id);

                    result.Add(driver);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// A Intel dá a componentes do chipset/processador nomes que citam duas famílias ao mesmo tempo,
    /// ex.: "Xeon(R) processor E3 - 1200 v2/3rd Gen Core processor DRAM Controller - 0150".
    /// O componente é o mesmo no Core i3/i5/i7 e no Xeon daquela geração; deixamos isso claro.
    /// </summary>
    private static string FriendlyName(string name)
    {
        var m = System.Text.RegularExpressions.Regex.Match(name,
            @"^Xeon\(R\) processor E3 - 1200 (v\d)/(\d+)\w* Gen Core processor (.+)$");
        return m.Success
            ? $"{m.Groups[3].Value} (Intel Core {m.Groups[2].Value}ª geração / Xeon E3 {m.Groups[1].Value})"
            : name;
    }

    private static DateTime? ParseWmiDate(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        try { return ManagementDateTimeConverter.ToDateTime(value).Date; }
        catch { return null; }
    }
}
