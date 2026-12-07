using System.Text.Json;
using ProgramConfiguration;

namespace ContinuousDeliveryMainProgram;

/// <summary>Writes product-specific maintenance settings to the payload directory.</summary>
internal static class MaintenanceConfigurationWriter
{
    public static void Write(InstallerBuildOptions options)
    {
        var configs = new Dictionary<string, ProductProgramOptions>();
        using var product = JsonDocument.Parse(File.ReadAllText(options.ProductInfoPath), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
        });
        if (ReadOptions<UninstallerOptions>("Uninstaller", "StartMenuGroupName", "UninstallShortcutName") is { } uninstaller)
        {
            if (ProductValue("UninstallExe") != "UninstallProgramWPF.exe")
                throw new InvalidDataException("Set UninstallExe to UninstallProgramWPF.exe in the product configuration when building the uninstaller.");
            if (string.IsNullOrWhiteSpace(ProductValue("ControlPanelDisplayName")))
                throw new InvalidDataException("The uninstaller requires a registered installation. Set ControlPanelDisplayName.");
            configs.Add("UninstallerConfig.json", uninstaller);
        }
        if (ReadOptions<UpdaterOptions>("Updater", "StartExe") is { } updater)
        {
            if (string.IsNullOrWhiteSpace(ProductValue("ControlPanelDisplayName")))
                throw new InvalidDataException("The updater requires a registered installation. Set ControlPanelDisplayName.");
            configs.Add("UpdaterConfig.json", updater);
        }
        foreach (var (fileName, configuration) in configs)
        {
            var json = JsonSerializer.Serialize(configuration, configuration.GetType(), ConfigurationJson.Options);
            File.WriteAllText(Path.Combine(options.PayloadDirectory, fileName), json);
        }

        string ProductValue(string name) => product.RootElement.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

        T? ReadOptions<T>(string section, params string[] extraFields) where T : ProductProgramOptions
        {
            if (!product.RootElement.TryGetProperty(section, out var settings) || settings.ValueKind == JsonValueKind.Null)
                return null;
            if (settings.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"{section} must be an object or null.");
            var fields = settings.EnumerateObject().ToDictionary(field => field.Name, field => field.Value);
            foreach (var name in new[] { "DisplayName", "MainProgram", "RegistryTag" }.Concat(extraFields))
            {
                if (!fields.TryAdd(name, product.RootElement.GetProperty(name)))
                    throw new InvalidDataException($"Specify {name} at the top level of the product configuration instead of {section}.{name}.");
            }
            return ConfigurationJson.Parse<T>(JsonSerializer.Serialize(fields));
        }

    }
}
