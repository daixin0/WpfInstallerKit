using ContinuousDeliveryMainProgram.MSBuild;

namespace ContinuousDeliveryMainProgram;

/// <summary>The UI framework selected in JSON determines how image resources are built.</summary>
public enum InstallerUIFramework
{
    Wpf,
    Avalonia
}

/// <summary>Fixed build conventions. The generator uses group labels to recognize its output on subsequent runs.</summary>
public static class InstallerProjectRules
{
    // Fixed project properties shared by WPF and Avalonia installers.
    public const string OutputType = "WinExe";
    public const string Nullable = "enable";
    public const string ImplicitUsings = "enable";
    public const string OutputPath = @"$(SolutionDir)\Output";
    public const string BaseOutputPath = @"$(SolutionDir)\Output";
    public const bool AppendTargetFrameworkToOutputPath = false;
    public const bool AppendRuntimeIdentifierToOutputPath = false;

    // Publish settings are fixed. The configuration supplies project, resource, and icon settings.
    public const string Configuration = "Release";
    public const string RuntimeIdentifier = "win-x64";
    public const bool SelfContained = false;

    // The payload directory and its logical resource prefix share a fixed name.
    public const string ResourceDirectoryName = "Resources";
    public const string ManifestFileName = "ResourceFileList.json";
    public const string ResourceGroupLabel = "InstallerPackageResources";
    public const string PropertyGroupLabel = "InstallerPackageProperties";
    public const string LegacyResourcesImport = "InstallerResources.g.targets";

    public static string GetProjectRelativePath(InstallerUIFramework framework) => framework switch
    {
        InstallerUIFramework.Wpf => "../InstallProgramWPF/InstallProgramWPF.csproj",
        InstallerUIFramework.Avalonia => "../InstallProgramAvalonia/InstallProgramAvalonia.csproj",
        _ => throw new ArgumentOutOfRangeException(nameof(framework))
    };

    public static bool UsesWpf(InstallerUIFramework framework) => framework switch
    {
        InstallerUIFramework.Wpf => true,
        InstallerUIFramework.Avalonia => false,
        _ => throw new ArgumentOutOfRangeException(nameof(framework))
    };

    public static MsBuildItem CreateImageResource(InstallerUIFramework framework, string include) => framework switch
    {
        InstallerUIFramework.Wpf => new MsBuildResource { Include = include },
        InstallerUIFramework.Avalonia => new MsBuildAvaloniaResource { Include = include },
        _ => throw new ArgumentOutOfRangeException(nameof(framework))
    };
}



