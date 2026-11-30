using System.Diagnostics;
using ContinuousDeliveryMainProgram.MSBuild;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ContinuousDeliveryMainProgram;

/// <summary>Prepares installer resources and runs dotnet publish.</summary>
public static class InstallerPackageBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static async Task BuildAsync(InstallerBuildOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        InstallerBuildConfiguration.Validate(options);
        RequireFile(options.GetProjectPath());
        RequireFile(options.ConfigPath);
        RequireFile(options.IconPath);
        RequireFile(options.LogoPath);
        PrepareResources(options);
        await PublishProjectAsync(options, cancellationToken);
    }

    private static async Task PublishProjectAsync(InstallerBuildOptions options, CancellationToken cancellationToken)
    {
        var projectPath = options.GetProjectPath();
        var startInfo = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(projectPath))!
        };
        // ArgumentList handles spaces and other characters in individual arguments.
        string[] arguments =
        [
            "publish", Path.GetFullPath(projectPath),
            "--configuration", InstallerProjectRules.Configuration,
            "--runtime", InstallerProjectRules.RuntimeIdentifier,
            "--self-contained", InstallerProjectRules.SelfContained ? "true" : "false",
            "-p:SolutionDir=" + EscapeMsBuild(options.GetSolutionDirectory() + Path.DirectorySeparatorChar),
            "--output", options.GetOutputDirectory(),
            "--verbosity", "normal", "--tl:off"
        ];
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        Console.WriteLine($"正在生成安装器 {Path.GetFileName(projectPath)}，MSBuild 日志如下：");
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("无法启动 dotnet publish。");
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            throw;
        }

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"项目发布失败：{projectPath}，退出码：{process.ExitCode}。");
    }

    /// <summary>Writes resources and the manifest, replacing generated project items on subsequent runs.</summary>
    public static void PrepareResources(InstallerBuildOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        InstallerBuildConfiguration.Validate(options);
        var resourceOptions = options.Resources;
        var projectPath = RequireFile(options.GetProjectPath());
        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        var payloadDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.PayloadDirectory));
        if (!Directory.Exists(payloadDirectory))
            throw new DirectoryNotFoundException(payloadDirectory);
        RequireFile(options.ConfigPath);
        RequireFile(options.IconPath);
        RequireFile(options.LogoPath);
        // Product information may contain comments. Embed standard JSON for DataContractJsonSerializer.
        using var productInfo = JsonDocument.Parse(File.ReadAllText(options.ConfigPath), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var productInfoJson = JsonSerializer.Serialize(productInfo.RootElement, JsonOptions);
        // Avoid recursively packaging build outputs or previous publish results.
        if (IsInside(projectDirectory, payloadDirectory) ||
            IsInside(payloadDirectory, projectDirectory) ||
            IsInside(options.GetOutputDirectory(), payloadDirectory))
            throw new ArgumentException("待安装文件目录必须独立于项目目录，且不能包含发布目录。");

        var generated = Path.Combine(InstallerProjectRules.ResourceDirectoryName, "Generated");
        Directory.CreateDirectory(Path.Combine(projectDirectory, generated));
        var generatedProject = options.UIFramework == InstallerUIFramework.Wpf;
        var projectFile = generatedProject ? MsBuildProjectFile.Create() : MsBuildProjectFile.Load(projectPath);
        var resourcePrefix = generatedProject ? "InstallProgramWPF." : "$(RootNamespace).";

        MaintenanceConfigurationWriter.Write(options);
        var files = Directory.EnumerateFiles(payloadDirectory, "*", SearchOption.AllDirectories)
            .Where(path => !IsEnvironmentInstaller(Path.GetRelativePath(payloadDirectory, path)))
            .Where(path => !resourceOptions.ExcludedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path =>
            {
                var relativePath = Path.GetRelativePath(payloadDirectory, path);
                return new FileData
                {
                    FileName = Path.GetFileName(path),
                    FilePath = relativePath,
                    ResourceName = GetResourceName(relativePath)
                };
            }).ToList();

        if (files.Select(file => file.ResourceName).Distinct(StringComparer.Ordinal).Count() != files.Count)
            throw new InvalidDataException("待安装文件存在重复的清单资源名称，请调整文件或目录名。");

        var resources = new MsBuildItemGroup { Label = InstallerProjectRules.ResourceGroupLabel };
        foreach (var file in files)
        {
            var include = Path.Combine(InstallerProjectRules.ResourceDirectoryName, "Payload", file.FilePath);
            CopyFile(Path.Combine(payloadDirectory, file.FilePath), Path.Combine(projectDirectory, include));
            resources.Items.Add(new MsBuildEmbeddedResource
            {
                Include = EscapeMsBuild(include),
                Metadata = [new MsBuildLogicalName { Value = resourcePrefix + InstallerProjectRules.ResourceDirectoryName + "." + EscapeMsBuild(file.ResourceName) }]
            });
        }

        File.WriteAllText(Path.Combine(projectDirectory, generated, InstallerProjectRules.ManifestFileName),
            JsonSerializer.Serialize(files, JsonOptions));
        File.WriteAllText(Path.Combine(projectDirectory, generated, resourceOptions.ConfigFileName), productInfoJson);
        CopyFile(options.IconPath, Path.Combine(projectDirectory, generated, resourceOptions.IconFileName));
        CopyFile(options.LogoPath, Path.Combine(projectDirectory, generated, resourceOptions.LogoFileName));

        foreach (var name in new[] { InstallerProjectRules.ManifestFileName, resourceOptions.ConfigFileName })
            resources.Items.Add(new MsBuildEmbeddedResource
            {
                Include = EscapeMsBuild(Path.Combine(generated, name)), Metadata = [new MsBuildLogicalName { Value = resourcePrefix + (name == resourceOptions.ConfigFileName ? "InstallerProductInfo.json" : name) }]
            });
        foreach (var name in new[] { resourceOptions.IconFileName, resourceOptions.LogoFileName })
        {
            var image = InstallerProjectRules.CreateImageResource(options.UIFramework, EscapeMsBuild(Path.Combine(generated, name)));
            if (options.UIFramework == InstallerUIFramework.Wpf && name == resourceOptions.LogoFileName)
                image.Metadata.Add(new MsBuildLogicalName { Value = "installLogo.png" });
            resources.Items.Add(image);
        }

        var project = projectFile.Project;
        // Remove the legacy generated import while preserving other imports.
        project.Elements.RemoveAll(element => element is MsBuildImport import &&
            string.Equals(import.Project, InstallerProjectRules.LegacyResourcesImport, StringComparison.OrdinalIgnoreCase));
        project.SetGeneratedGroup(CreateProjectProperties(options, productInfo.RootElement));
        project.SetGeneratedGroup(resources);
        projectFile.Save(generatedProject ? Path.Combine(projectDirectory, generated, "InstallerPackage.props") : projectPath);
    }

    private static MsBuildPropertyGroup CreateProjectProperties(InstallerBuildOptions options, JsonElement product)
    {
        var settings = options.Project;
        var group = new MsBuildPropertyGroup
        {
            Label = InstallerProjectRules.PropertyGroupLabel,
            Properties =
            [
                new MsBuildOutputType { Value = InstallerProjectRules.OutputType },
                new MsBuildTargetFramework { Value = settings.TargetFramework },
                new MsBuildNullable { Value = InstallerProjectRules.Nullable },
                new MsBuildImplicitUsings { Value = InstallerProjectRules.ImplicitUsings },
                new MsBuildUseWPF { Value = XmlBoolean(InstallerProjectRules.UsesWpf(options.UIFramework)) },
                new MsBuildOutputPath { Value = InstallerProjectRules.OutputPath },
                new MsBuildBaseOutputPath { Value = InstallerProjectRules.BaseOutputPath },
                new MsBuildAppendTargetFrameworkToOutputPath { Value = XmlBoolean(InstallerProjectRules.AppendTargetFrameworkToOutputPath) },
                new MsBuildAppendRuntimeIdentifierToOutputPath { Value = XmlBoolean(InstallerProjectRules.AppendRuntimeIdentifierToOutputPath) },
                new MsBuildValue { Value = EscapeMsBuild(Path.Combine("Resources", "Generated", options.Resources.IconFileName)) }
            ]
        };
        foreach (var (property, field) in new[] { ("Product", "DisplayName"), ("AssemblyTitle", "DisplayName"), ("Company", "Publisher"), ("Version", "Version") })
        {
            if (product.TryGetProperty(field, out var value) && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                var element = new System.Xml.XmlDocument().CreateElement(property);
                element.InnerText = EscapeMsBuild(value.GetString()!);
                group.Properties.Add(element);
            }
        }
        if (settings.AssemblyName is not null)
            group.Properties.Add(new MsBuildAssemblyName { Value = EscapeMsBuild(settings.AssemblyName) });
        if (settings.RootNamespace is not null)
            group.Properties.Add(new MsBuildRootNamespace { Value = EscapeMsBuild(settings.RootNamespace) });
        return group;
    }

    private static string XmlBoolean(bool value) => value ? "true" : "false";

    // Skip offline runtime installers while retaining application runtime files and DLL dependencies.
    internal static bool IsEnvironmentInstaller(string relativePath)
    {
        var parts = relativePath.Split(['/', '\\']);
        if (parts.Take(parts.Length - 1).Any(part => part.Equals("Environmental", StringComparison.OrdinalIgnoreCase)))
            return true;
        var name = parts[^1];
        return Regex.IsMatch(name, @"^(?:NDP.*|vc_redist[.].*|vcredist[_].*|dotnet-runtime-.*|windowsdesktop-runtime-.*|aspnetcore-runtime-.*|dotnet-sdk-.*)[.]exe$", RegexOptions.IgnoreCase);
    }

    private static string RequireFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("找不到构建输入文件。", fullPath);
        return fullPath;
    }

    private static bool IsInside(string path, string directory) =>
        path.Equals(directory, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private static void CopyFile(string source, string destination)
    {
        if (Path.GetFullPath(source).Equals(Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
    }

    private static string GetResourceName(string path) =>
        string.Join(".", path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Select(part => Regex.IsMatch(part, @"^\d+$") ? "_" + part : part));

    private static string EscapeMsBuild(string value) =>
        Regex.Replace(value, @"[%$@();'*?]", match => $"%{(int)match.Value[0]:X2}");
}








