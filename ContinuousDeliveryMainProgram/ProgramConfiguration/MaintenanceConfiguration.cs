using System.Reflection;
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

public sealed class UpdaterOptions : ProductProgramOptions
{
    public required string StartExe { get; set; }
    public string VersionManifestUrl { get; set; } = "";
    public int RequestTimeoutSeconds { get; set; } = 30;

    public override void Validate()
    {
        base.Validate();
        ConfigurationJson.ValidateName(StartExe);
        if (!StartExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("StartExe must be an executable filename ending in .exe.");
        ArgumentNullException.ThrowIfNull(VersionManifestUrl);
        if (VersionManifestUrl.Length > 0)
            ConfigurationJson.RequireHttpOrHttps(VersionManifestUrl);
        if (RequestTimeoutSeconds is < 1 or > 600)
            throw new ArgumentException("RequestTimeoutSeconds must be between 1 and 600.");
    }
}

public static class ConfigurationJson
{
    public const string ResourceName = "ProgramConfiguration.json";
    public static JsonSerializerOptions Options { get; } = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    public static T Load<T>(string path) where T : ProductProgramOptions => Parse<T>(File.ReadAllText(path));

    public static T LoadEmbedded<T>(Assembly assembly) where T : ProductProgramOptions
    {
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException("The embedded product configuration is missing. Rebuild the application.");
        using var reader = new StreamReader(stream);
        return Parse<T>(reader.ReadToEnd());
    }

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

    public static Uri RequireHttpOrHttps(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("The update URL must be an absolute HTTP or HTTPS URL without embedded credentials.");
        return uri;
    }
}
