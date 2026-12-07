using Microsoft.Win32;
using System.IO;
using System.Xml.Linq;

namespace InstallProgramWPF.Helpers;

/// <summary>Reads the application's .NET Framework requirement without installing the runtime.</summary>
internal static class PayloadRuntimeCheck
{
    internal static int RequiredRelease(Version version) => version.ToString() switch
    {
        "4.5" => 378389, "4.5.1" => 378675, "4.5.2" => 379893,
        "4.6" => 393295, "4.6.1" => 394254, "4.6.2" => 394802,
        "4.7" => 460798, "4.7.1" => 461308, "4.7.2" => 461808,
        "4.8" => 528040, "4.8.1" => 533320,
        _ => -1
    };

    public static string? GetWarning(string executable)
    {
        using var config = ResourceFileHelper.OpenPayloadFile(executable + ".config");
        if (config is null) return null;
        var runtime = XDocument.Load(config).Root?.Element("startup")?.Elements("supportedRuntime")
            .FirstOrDefault(element => ((string?)element.Attribute("sku"))?.StartsWith(".NETFramework,Version=v", StringComparison.OrdinalIgnoreCase) == true);
        var sku = (string?)runtime?.Attribute("sku");
        if (sku is null) return null;
        var versionText = sku.Split("Version=v", StringSplitOptions.None)[1].Split(',')[0];
        if (!Version.TryParse(versionText, out var version))
            return "Could not determine the runtime requirements. Check the application configuration.";
        int required = RequiredRelease(version);
        if (required < 0)
            return $"Confirm that .NET Framework {version} is installed. The installer cannot detect this version automatically.";
        // Microsoft's minimum Release values also accept compatible newer versions.
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full");
        return key?.GetValue("Release") is int installed && installed >= required ? null
            : $"Install .NET Framework {version} or a compatible later version before running this installer. The runtime is distributed separately.";
    }
}
