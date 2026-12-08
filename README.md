# WpfInstallerKit

WpfInstallerKit packages a prebuilt Windows desktop application into a WPF installer. Multiple products can share the same updater and uninstaller. Each product has a single configuration file for its name, startup executable, update URL, and uninstall settings.

Open `WpfInstallerKit.sln` in Visual Studio to work with the installer, updater, uninstaller, and build tool.

## Prepare the payload directory

Install the .NET 10 SDK on a Windows x64 build machine. Put the prebuilt application and its dependencies in a writable directory. The example configuration uses this layout:

```text
F:/GitCode/Filigree/Output/
  ModularityIDEDemo.exe
  InstallerAssets/
    InstallerProductInfo.json
    install.ico
    installLogo.png
    LicenseAgreement.md
```

During packaging, the tool creates `InstallerAssets/`, copies in any missing files from its bundled defaults, and reads all four files from the payload's copy. Edit those copies to customize the next build. Existing files are preserved, and the asset directory is excluded from the installed payload and update manifest.

The installer uses `InstallerAssets/LicenseAgreement.md` by default. To use your own UTF-8 Markdown agreement, place it in `InstallerAssets/` and set `Resources.AgreementFileName` to its filename. The installer embeds the text for offline reading and supports headings, paragraphs, simple lists, bold, italics, and HTTP(S) links.

## Build the installer

1. Prepare the payload at `F:/GitCode/Filigree/Output`, the default in the [embedded build example](ContinuousDeliveryMainProgram/BuildExamples/installer-build.example.json), or pass another existing directory when running the tool. The build tool looks up the icon and logo by filename in InstallerAssets.
2. Edit the product JSON in `InstallerAssets/`. For a new product, you can start with the [default product configuration](ContinuousDeliveryMainProgram/DefaultInstallerAssets/InstallerProductInfo.json). Use the top-level fields for the product name, version, publisher, startup executable, and shortcuts. Configure the update service under `Updater` and the directories to preserve during uninstallation under `Uninstaller`.
3. Run the following command from the repository root.

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release
```

To package another directory, append `-- "D:\My App\Output"` to the command. To use an external configuration, append `-- "D:\Configs\build.json"`. The tool treats an existing directory as the payload and opens any other supplied path as a configuration file. A missing directory therefore produces a file or path error.

The default output is `Output/InstallProgramWPF.exe`. The build tool first publishes the uninstaller and updater for Windows x64 and copies both publish outputs, including their dependencies, into the payload directory. It writes the updater and uninstaller configuration files to the payload directory, applies the file filters, and embeds the selected files, product information, and icon in the installer. The example excludes debug symbols, logs, and common runtime installers.

## Run the installer

The installer ships as a single executable and requires the **.NET 10 Desktop Runtime (x64)** on the target machine. Windows requests administrator privileges at startup. The installer calculates the required disk space from the sizes of the embedded files. The application you package has its own runtime requirements.

Select **BIM Add-in License Agreement** on the home page to read the agreement. Scroll through the text and select **Back** to return. **Express install** uses the default installation directory. **Custom install** lets you choose a different location and check the required and available disk space before installing.

## Publish an update

1. Set `Updater.VersionManifestUrl` in the product configuration before building. The sample leaves this field empty.
2. Upload the files listed in `Output/UpdateManifest.json` from `InstallProgramWPF/Resources/Payload`, preserving their paths relative to the manifest URL.
3. Publish the manifest at the configured HTTP or HTTPS URL once the files are available.

The installer places a copy of the release manifest in the installation directory. The updater checks the installed version, local manifest, and file hashes. A difference in any of them triggers an update prompt.

| File state | Action after confirmation |
| --- | --- |
| Listed on the server and missing locally | Download |
| Listed on the server with a different local SHA-256 hash | Replace |
| Listed on the server with a matching local hash | Keep |
| Listed only in the previous local manifest | Delete if present |
| Outside both manifests | Leave untouched |

Older installations without a local manifest adopt the server manifest and skip deletion on the first update. The updater verifies the local manifest and all listed file hashes before recording the release version.

For instructions on configuring multiple products, publishing the maintenance tools, and locating build outputs, see the [build tool guide](ContinuousDeliveryMainProgram/README.md).
