namespace RemoVix.Models;

public class InstalledApplication
{
    public string DisplayName { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string DisplayVersion { get; set; } = string.Empty;
    public string InstallDate { get; set; } = string.Empty;
    public long EstimatedSizeBytes { get; set; }
    public string InstallLocation { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public bool IsMsi { get; set; }
    public string RegistryKeyPath { get; set; } = string.Empty;
    public string RegistryHive { get; set; } = string.Empty;

    public string EstimatedSizeDisplay
    {
        get
        {
            if (EstimatedSizeBytes <= 0) return "—";
            if (EstimatedSizeBytes < 1024 * 1024)
                return $"{EstimatedSizeBytes / 1024.0:F1} KB";
            if (EstimatedSizeBytes < 1024L * 1024 * 1024)
                return $"{EstimatedSizeBytes / (1024.0 * 1024):F1} MB";
            return $"{EstimatedSizeBytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }
}