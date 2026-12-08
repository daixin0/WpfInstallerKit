using System.Text.Json;
using System.Text.Json.Serialization;

namespace ContinuousDeliveryMainProgram;

public static class InstallerBuildConfiguration
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    /// <summary>Accepts line and block comments. Input paths are relative to the configuration file.</summary>
    public static InstallerBuildOptions Load(string path)
    {
        var fullPath = Path.GetFullPath(path);
        using var stream = File.OpenRead(fullPath);
        return Read(stream, Path.GetDirectoryName(fullPath)!, null);
    }

    public static InstallerBuildOptions LoadExample(string? payloadDirectory)
    {
        using var stream = typeof(InstallerBuildConfiguration).Assembly.GetManifestResourceStream("BuildExamples.installer-build.example.json")
            ?? throw new InvalidDataException("Missing embedded example configuration.");
        return Read(stream, AppContext.BaseDirectory, payloadDirectory);
    }

    private static InstallerBuildOptions Read(Stream stream, string directory, string? payloadDirectory)
    {
        var options = JsonSerializer.Deserialize<InstallerBuildOptions>(stream, JsonOptions)
            ?? throw new InvalidDataException("The build configuration is empty.");
        options.PayloadDirectory = payloadDirectory is null ? Resolve(options.PayloadDirectory) : Path.GetFullPath(payloadDirectory);
        Validate(options);
        return options;

        string Resolve(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            return Path.GetFullPath(value, directory);
        }
    }

    public static void Validate(InstallerBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options.Project);
        ArgumentNullException.ThrowIfNull(options.Resources);
        var project = options.Project;
        var projectPath = options.GetProjectPath();
        ArgumentException.ThrowIfNullOrWhiteSpace(project.TargetFramework);
        if (project.AssemblyName is not null)
            ValidateName(project.AssemblyName);
        if (project.RootNamespace is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(project.RootNamespace);

        var payloadDirectory = Path.GetFullPath(options.PayloadDirectory);
        var installerDirectory = Path.GetDirectoryName(projectPath)!;
        if (ContainsDirectory(payloadDirectory, installerDirectory) || ContainsDirectory(installerDirectory, payloadDirectory) ||
            ContainsDirectory(payloadDirectory, options.GetOutputDirectory()))
            throw new ArgumentException("PayloadDirectory must be separate from the installer project and must not contain the publish directory.");

        var resources = options.Resources;
        string[] names = [InstallerProjectRules.ResourceDirectoryName, InstallerProjectRules.ManifestFileName, resources.ConfigFileName,
            resources.IconFileName, resources.LogoFileName, resources.AgreementFileName];
        foreach (var name in names)
            ValidateName(name);
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
            throw new ArgumentException("Resource directory and generated file names must be unique.");
        string[] reserved = ["bin", "obj", Path.GetFileName(projectPath)];
        if (names.Any(name => reserved.Contains(name, StringComparer.OrdinalIgnoreCase)))
            throw new ArgumentException("Resource names must not conflict with the project file, bin, or obj.");
        ArgumentNullException.ThrowIfNull(resources.ExcludedExtensions);
        if (resources.ExcludedExtensions.Any(extension => string.IsNullOrWhiteSpace(extension) ||
                !extension.StartsWith('.') || extension.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new ArgumentException("Each ExcludedExtensions entry must start with a period, for example .pdb.");
    }

    private static bool ContainsDirectory(string parent, string child) =>
        Path.TrimEndingDirectorySeparator(parent).Equals(Path.TrimEndingDirectorySeparator(child), StringComparison.OrdinalIgnoreCase) ||
        child.StartsWith(Path.TrimEndingDirectorySeparator(parent) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.EndsWith('.') || name.EndsWith(' '))
            throw new ArgumentException($"Enter a valid file or directory name without a path: {name}");
    }
}
