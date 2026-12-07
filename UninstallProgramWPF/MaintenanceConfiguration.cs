using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProgramConfiguration;

public abstract class ProductProgramOptions
{
    public required string DisplayName { get; set; }
    public required string MainProgram { get; set; }
    public required string RegistryTag { get; set; }

    public virtual void Validate()
    {
        ConfigurationJson.ValidateName(DisplayName);
        ConfigurationJson.ValidateName(MainProgram);
        if (MainProgram.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Set MainProgram to the process name without .exe.");
        ArgumentNullException.ThrowIfNull(RegistryTag);
        if (RegistryTag.IndexOfAny(['\\', '/', '{', '}']) >= 0)
            throw new ArgumentException("RegistryTag must not contain path separators or braces.");
    }

    public string GetRegistryKeyName(string uuid, string bios) => string.IsNullOrWhiteSpace(RegistryTag)
        ? "{" + uuid + "+" + bios + "}"
        : "{" + uuid + "+" + RegistryTag + "-" + bios + "}";
}

public sealed class UninstallerOptions : ProductProgramOptions
{
    public required string StartMenuGroupName { get; set; }
    public required string UninstallShortcutName { get; set; }
    public string[] PreservedDirectories { get; set; } = ["Resources"];

    public override void Validate()
    {
        base.Validate();
        ConfigurationJson.ValidateName(StartMenuGroupName, allowEmpty: true);
        ConfigurationJson.ValidateName(UninstallShortcutName, allowEmpty: true);
        ArgumentNullException.ThrowIfNull(PreservedDirectories);
        foreach (var directory in PreservedDirectories)
            ConfigurationJson.ValidateName(directory);
    }
}

public static class ConfigurationJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    public static T Load<T>(string path) where T : ProductProgramOptions => Parse<T>(File.ReadAllText(path));

    public static T Parse<T>(string json) where T : ProductProgramOptions
    {
        var options = JsonSerializer.Deserialize<T>(json, Options)
            ?? throw new InvalidDataException("The application configuration is empty.");
        options.Validate();
        return options;
    }

    public static void ValidateName(string name, bool allowEmpty = false)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (allowEmpty && name.Length == 0) return;
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.EndsWith(' '))
            throw new ArgumentException($"Enter a single valid name without a path: {name}");
    }

    public static Uri RequireHttps(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("The update URL must be an absolute HTTPS URL without embedded credentials.");
        return uri;
    }
}
