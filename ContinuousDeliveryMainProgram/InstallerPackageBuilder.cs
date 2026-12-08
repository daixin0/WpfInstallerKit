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
        if (!Directory.Exists(options.PayloadDirectory))
            throw new DirectoryNotFoundException(options.PayloadDirectory);
        await PrepareMaintenanceProgramsAsync(options, cancellationToken);
        PrepareResources(options);
        await PublishProjectAsync(options.GetProjectPath(), options.GetOutputDirectory(), options, cancellationToken);
    }

    private static async Task PrepareMaintenanceProgramsAsync(InstallerBuildOptions options, CancellationToken cancellationToken)
    {
        var stage = Directory.CreateTempSubdirectory("InstallerMaintenance-");
        try
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] maintenancePrograms = ["UninstallProgramWPF", "UpdateProgramWPF"];
            foreach (var name in maintenancePrograms)
            {
                var project = RequireFile(Path.Combine(options.GetSolutionDirectory(), name, name + ".csproj"));
                var directory = Path.Combine(stage.FullName, name);
                var publish = Path.Combine(directory, "publish");
                await PublishProjectAsync(project, publish, options, cancellationToken,
                    "-p:OutputPath=" + EscapeMsBuild(Path.Combine(directory, "build")),
                    "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
                    "-p:DebugType=None", "-p:DebugSymbols=false");
                RequireFile(Path.Combine(publish, name + ".exe"));
                foreach (var file in Directory.EnumerateFiles(publish, "*", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(publish, file);
                    if (!files.TryAdd(relative, file) && !FilesMatch(files[relative], file))
                        throw new InvalidDataException($"The maintenance programs require different versions of the same dependency: {relative}");
                }
            }
            foreach (var (relative, file) in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CopyFile(file, Path.Combine(options.PayloadDirectory, relative));
            }
            // Earlier publishes left these host files beside the maintenance executables.
            foreach (var name in maintenancePrograms)
            {
                File.Delete(Path.Combine(options.PayloadDirectory, name + ".deps.json"));
                File.Delete(Path.Combine(options.PayloadDirectory, name + ".runtimeconfig.json"));
            }
        }
        finally
        {
            stage.Delete(recursive: true);
        }
    }

    private static bool FilesMatch(string first, string second)
    {
        using var left = File.OpenRead(first);
        using var right = File.OpenRead(second);
        return left.Length == right.Length && System.Security.Cryptography.SHA256.HashData(left)
            .SequenceEqual(System.Security.Cryptography.SHA256.HashData(right));
    }

    private static async Task PublishProjectAsync(string projectPath, string outputDirectory, InstallerBuildOptions options,
        CancellationToken cancellationToken, params string[] extraArguments)
    {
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
            "--output", outputDirectory,
            .. extraArguments,
            "--verbosity", "normal", "--tl:off"
        ];
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        Console.WriteLine($"Publishing {Path.GetFileName(projectPath)}. MSBuild output follows.");
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start dotnet publish.");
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
            throw new InvalidOperationException($"Could not publish {projectPath}. Exit code: {process.ExitCode}.");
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
        EnsurePayloadAssets(options);
        // Product information may contain comments. Embed standard JSON for DataContractJsonSerializer.
        using var productInfo = JsonDocument.Parse(File.ReadAllText(options.ProductInfoPath), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var productInfoJson = JsonSerializer.Serialize(productInfo.RootElement, JsonOptions);
        // Avoid recursively packaging build outputs or previous publish results.
        if (IsInside(projectDirectory, payloadDirectory) ||
            IsInside(payloadDirectory, projectDirectory) ||
            IsInside(options.GetOutputDirectory(), payloadDirectory))
            throw new ArgumentException("The payload directory must be separate from the installer project and must not contain the publish directory.");

        var generated = Path.Combine(InstallerProjectRules.ResourceDirectoryName, "Generated");
        Directory.CreateDirectory(Path.Combine(projectDirectory, generated));
        var projectFile = MsBuildProjectFile.Create();
        const string resourcePrefix = "InstallProgramWPF.";

        MaintenanceConfigurationWriter.Write(options);
        const string updateManifestName = "UpdateManifest.json";
        if (Directory.Exists(Path.Combine(payloadDirectory, updateManifestName)))
            throw new InvalidDataException("UpdateManifest.json is reserved for the update manifest.");
        var files = Directory.EnumerateFiles(payloadDirectory, "*", SearchOption.AllDirectories)
            .Where(path => !IsInside(path, Path.Combine(payloadDirectory, InstallerBuildOptions.AssetDirectory)))
            .Where(path => !Path.GetRelativePath(payloadDirectory, path).Equals(updateManifestName, StringComparison.OrdinalIgnoreCase))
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

        if (files.Select(file => file.ResourceName).Append(updateManifestName).Distinct(StringComparer.Ordinal).Count() != files.Count + 1)
            throw new InvalidDataException("Duplicate resource names in the payload. Rename the conflicting files or directories.");

        var resources = new MsBuildItemGroup { Label = InstallerProjectRules.ResourceGroupLabel };
        var agreementName = resourceOptions.AgreementFileName;
        var agreementInclude = Path.Combine(generated, "Agreement", agreementName);
        CopyFile(options.AgreementPath, Path.Combine(projectDirectory, agreementInclude));
        resources.Items.Add(new MsBuildEmbeddedResource
        {
            Include = EscapeMsBuild(agreementInclude),
            Metadata = [new MsBuildLogicalName { Value = resourcePrefix + "LicenseAgreement" }]
        });
        var updateFiles = new List<object>();
        foreach (var file in files)
        {
            var include = Path.Combine(InstallerProjectRules.ResourceDirectoryName, "Payload", file.FilePath);
            CopyFile(Path.Combine(payloadDirectory, file.FilePath), Path.Combine(projectDirectory, include));
            using var input = File.OpenRead(Path.Combine(projectDirectory, include));
            updateFiles.Add(new { path = file.FilePath.Replace('\\', '/'), sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input)) });
            resources.Items.Add(new MsBuildEmbeddedResource
            {
                Include = EscapeMsBuild(include),
                Metadata = [new MsBuildLogicalName { Value = resourcePrefix + InstallerProjectRules.ResourceDirectoryName + "." + EscapeMsBuild(file.ResourceName) }]
            });
        }

        Directory.CreateDirectory(options.GetOutputDirectory());
        var serverManifest = Path.Combine(options.GetOutputDirectory(), updateManifestName);
        File.WriteAllText(serverManifest,
            JsonSerializer.Serialize(new { releaseVersion = productInfo.RootElement.GetProperty("Version").GetString(), files = updateFiles }, JsonOptions));
        CopyFile(serverManifest, Path.Combine(projectDirectory, generated, updateManifestName));
        files.Add(new FileData { FileName = updateManifestName, FilePath = updateManifestName, ResourceName = updateManifestName });
        resources.Items.Add(new MsBuildEmbeddedResource
        {
            Include = EscapeMsBuild(Path.Combine(generated, updateManifestName)),
            Metadata = [new MsBuildLogicalName { Value = resourcePrefix + InstallerProjectRules.ResourceDirectoryName + "." + updateManifestName }]
        });
        File.WriteAllText(Path.Combine(projectDirectory, generated, InstallerProjectRules.ManifestFileName),
            JsonSerializer.Serialize(files, JsonOptions));
        File.WriteAllText(Path.Combine(projectDirectory, generated, resourceOptions.ConfigFileName), productInfoJson);
        CopyFile(options.IconPath, Path.Combine(projectDirectory, generated, resourceOptions.IconFileName));
        CopyFile(options.LogoPath, Path.Combine(projectDirectory, generated, resourceOptions.LogoFileName));

        foreach (var name in new[] { InstallerProjectRules.ManifestFileName, resourceOptions.ConfigFileName })
            resources.Items.Add(new MsBuildEmbeddedResource
            {
                Include = EscapeMsBuild(Path.Combine(generated, name)), Metadata = [new MsBuildLogicalName { Value = resourcePrefix + (name == resourceOptions.ConfigFileName ? "ProductConfiguration" : name) }]
            });
        foreach (var name in new[] { resourceOptions.IconFileName, resourceOptions.LogoFileName })
        {
            var image = new MsBuildResource { Include = EscapeMsBuild(Path.Combine(generated, name)) };
            if (name == resourceOptions.LogoFileName)
                image.Metadata.Add(new MsBuildLogicalName { Value = "installLogo.png" });
            resources.Items.Add(image);
        }

        var project = projectFile.Project;
        // Remove the legacy generated import while preserving other imports.
        project.Elements.RemoveAll(element => element is MsBuildImport import &&
            string.Equals(import.Project, InstallerProjectRules.LegacyResourcesImport, StringComparison.OrdinalIgnoreCase));
        project.SetGeneratedGroup(CreateProjectProperties(options, productInfo.RootElement));
        project.SetGeneratedGroup(resources);
        projectFile.Save(Path.Combine(projectDirectory, generated, "InstallerPackage.props"));
    }

    private static void EnsurePayloadAssets(InstallerBuildOptions options)
    {
        var directory = Directory.CreateDirectory(Path.Combine(options.PayloadDirectory, InstallerBuildOptions.AssetDirectory));
        CopyMissing(options.ProductInfoPath, "InstallerProductInfo.json");
        CopyMissing(options.IconPath, "install.ico");
        CopyMissing(options.LogoPath, "installLogo.png");
        CopyMissing(options.AgreementPath, "LicenseAgreement.md");

        void CopyMissing(string target, string template)
        {
            if (File.Exists(target)) return;
            var temporary = Path.Combine(directory.FullName, Path.GetRandomFileName());
            try
            {
                using var source = typeof(InstallerPackageBuilder).Assembly.GetManifestResourceStream("DefaultInstallerAssets." + template)
                    ?? throw new InvalidDataException($"Missing embedded asset: {template}");
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                    source.CopyTo(output);
                try { File.Move(temporary, target); }
                catch (IOException) when (File.Exists(target)) { /* Another build created the asset. */ }
            }
            finally { File.Delete(temporary); }
        }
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
                new MsBuildUseWPF { Value = "true" },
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
            throw new FileNotFoundException($"Build input file not found: {fullPath}", fullPath);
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
