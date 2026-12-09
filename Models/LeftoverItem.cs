namespace RemoVix.Models;

public enum LeftoverType { File, Folder, RegistryKey, RegistryValue }

public class LeftoverItem
{
    public string Path { get; set; } = string.Empty;
    public LeftoverType Type { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
    public string Confidence { get; set; } = "Low";
}