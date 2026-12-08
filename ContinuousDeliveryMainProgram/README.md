# Installer build tool

`ContinuousDeliveryMainProgram` packages a prebuilt application as a Windows x64 installer. The tool writes the updater and uninstaller configurations to the application's payload directory before packaging it.

## Configure a product

Set `PayloadDirectory` in the [build configuration](BuildExamples/installer-build.example.json). Relative input paths resolve against the directory containing that configuration file. The tool embeds the example configuration from `BuildExamples/` and four templates from `DefaultInstallerAssets/`.

On each packaging run, the tool creates `InstallerAssets/` under the payload directory if needed. It copies each missing template there under the configured filename, then reads the product JSON, icon, logo, and Markdown agreement from that directory. For example, setting `Resources.ConfigFileName` to `Demo.json` creates `InstallerAssets/Demo.json` from the default product JSON on first use. Subsequent runs preserve edits to that file. For a custom license, set `"AgreementFileName": "ProductTerms.md"` inside `Resources`. The tool reads `InstallerAssets/ProductTerms.md`. If that file is missing, the tool copies the bundled agreement to that path before packaging. Older configurations that omit the setting continue to use `LicenseAgreement.md`.

| Build setting | Value |
| --- | --- |
| `PayloadDirectory` | Directory containing the prebuilt application. Keep it separate from the installer project and the installer output directory. |
| `Resources.ConfigFileName` | Product JSON filename, such as `InstallerProductInfo.json`. Place it in InstallerAssets/ under the payload directory. |
| `Resources.IconFileName`, `Resources.LogoFileName` | Names of the ICO and PNG files in InstallerAssets under the payload directory. |
| `Resources.AgreementFileName` | Markdown agreement filename in `InstallerAssets/`. Defaults to `LicenseAgreement.md`. |
| `Resources.ExcludedExtensions` | File extensions to skip. The example excludes `.pdb` and `.log`. |
| `Project.AssemblyName` | Installer filename without the extension. |

Run the build tool from the repository root.

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release -- ContinuousDeliveryMainProgram/BuildExamples/installer-build.example.json
```

The tool accepts one optional positional argument and prints MSBuild output to the console.

| Argument after the executable | Configuration used | Payload directory |
| --- | --- | --- |
| None | Embedded example | `F:/GitCode/Filigree/Output` |
| An existing directory, such as `"D:\My App\Output"` | Embedded example | The supplied directory |
| A file, such as `"D:\Configs\build.json"` | Supplied JSON file | Its `PayloadDirectory`, resolved relative to the configuration file if necessary |

With `dotnet run`, place the argument after `--`. Directory existence determines how the argument is interpreted, regardless of its extension. Create the payload directory before invoking the tool. A nonexistent path is opened as a configuration file and produces an error.

When migrating an older build configuration, remove `UIFramework` and replace `ConfigPath` with `Resources.ConfigFileName`. The tool uses the WPF installer project for every product.

## Package the updater and uninstaller

The tool first publishes the uninstaller and updater as single-file executables that require the .NET 10 Desktop Runtime. It copies the published files into the payload directory. Each executable includes its own `.deps.json` and `.runtimeconfig.json`. The tool removes any older standalone copies of those files for the two maintenance programs, collects the installation resources, and publishes the installer.

Set `ControlPanelDisplayName` when enabling maintenance features. Use `Uninstaller.PreservedDirectories` to specify the top-level directories to keep during a normal uninstall. Omitting the `Updater` or `Uninstaller` section, or setting it to `null`, skips generation of its corresponding JSON file. When reusing a payload directory, check for older executables and JSON files. Any existing files that pass the packaging filters are included.

## Publish an incremental update

1. Upload each file listed in `Output/UpdateManifest.json` from `InstallProgramWPF/Resources/Payload`. Preserve its path relative to the manifest URL.
2. Once the files are available, publish the manifest at the HTTP or HTTPS address configured in `Updater.VersionManifestUrl`.

The manifest contains a `releaseVersion` and a `files` list. Each entry has a `path` and a `sha256` hash. The installer places a copy of this manifest in the installation directory. A difference in the installed version, local manifest, or installed files triggers an update prompt.

After confirmation, the updater downloads missing files and replaces files whose hashes differ. It deletes a file only if the previous local manifest lists it and the server manifest has removed it. Files outside both manifests are preserved. The updater saves an exact copy of the server manifest locally. For older installations without a local manifest, the first update repairs the server-listed files and skips deletion. The updater runs from a working copy beside the installation directory so it can replace its own executable.

## Locate the build outputs

- The installer deploys `UpdaterConfig.json` and `UninstallerConfig.json` from the payload directory alongside the application files when present.
- `InstallProgramWPF/Resources/Payload` holds the application files collected for packaging. `InstallProgramWPF/Resources/Generated` holds the icon, product information, manifests, and generated MSBuild configuration.
- The final installer executable is in the repository's `Output` directory. Intermediate installer build files are in `InstallProgramWPF/obj/InstallerBuild`. Once the resources are ready, building the installer project in Visual Studio also triggers single-file publishing.
