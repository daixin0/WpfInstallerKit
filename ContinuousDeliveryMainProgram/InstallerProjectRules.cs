namespace ContinuousDeliveryMainProgram;

/// <summary>Fixed build conventions. The generator uses group labels to recognize its output on subsequent runs.</summary>
public static class InstallerProjectRules
{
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

    public const string ProjectRelativePath = "../InstallProgramWPF/InstallProgramWPF.csproj";
}
