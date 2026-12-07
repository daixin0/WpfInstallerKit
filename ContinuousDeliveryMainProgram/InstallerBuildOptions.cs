namespace ContinuousDeliveryMainProgram;

/// <summary>Build settings. Paths are relative to the configuration file and MSBuild expressions are preserved.</summary>
public sealed class InstallerBuildOptions
{

    /// <summary>Resolves the WPF installer project.</summary>
    public string GetProjectPath() => Path.GetFullPath(
        InstallerProjectRules.ProjectRelativePath, AppContext.BaseDirectory);
    public required string PayloadDirectory { get; set; }
    internal string ProductInfoPath => Path.Combine(AppContext.BaseDirectory, Resources.ConfigFileName);
    internal string IconPath => Path.GetFullPath(Path.Combine(PayloadDirectory, Resources.IconFileName));
    internal string LogoPath => Path.GetFullPath(Path.Combine(PayloadDirectory, Resources.LogoFileName));
    /// <summary>Uses the installer project's fixed output directory.</summary>
    internal string GetOutputDirectory() => Path.GetFullPath(
        InstallerProjectRules.OutputPath.Replace("$(SolutionDir)", GetSolutionDirectory()));

    internal string GetSolutionDirectory() => Path.GetFullPath("..", Path.GetDirectoryName(GetProjectPath())!);
    public InstallerProjectOptions Project { get; set; } = new();
    public InstallerResourceOptions Resources { get; set; } = new();
}

public sealed class InstallerProjectOptions
{
    /// <summary>Output assembly name without an extension. Use null to keep the project value.</summary>
    public string? AssemblyName { get; set; }
    public string? RootNamespace { get; set; }
    public string TargetFramework { get; set; } = "net10.0-windows";
}

public sealed class InstallerResourceOptions
{
    public string ConfigFileName { get; set; } = string.Empty;
    public string IconFileName { get; set; } = "install.ico";
    public string LogoFileName { get; set; } = "installLogo.png";
    public string[] ExcludedExtensions { get; set; } = [".pdb"];
}
