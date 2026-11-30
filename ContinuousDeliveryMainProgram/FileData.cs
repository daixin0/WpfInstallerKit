namespace ContinuousDeliveryMainProgram;

/// <summary>Installation file manifest with the original JSON property names.</summary>
public sealed class FileData
{
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string ResourceName { get; set; } = "";
    public bool IsJsonFile { get; set; }
    public bool IsIcoImage { get; set; }
}
