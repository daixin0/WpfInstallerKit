# WpfInstallerKit

WpfInstallerKit packages a prebuilt Windows desktop application into a WPF installer. Multiple products can share the same updater and uninstaller. Each product has a single configuration file for its name, startup executable, update URL, and uninstall settings.

Open `WpfInstallerKit.sln` in Visual Studio to work with the installer, updater, uninstaller, and build tool.

## Prepare the payload directory

Install the .NET 10 SDK on a Windows x64 build machine. Create a writable directory for the application executable and its dependencies. Place the installer icon (`install.ico`) and logo (`installLogo.png`) at the root of that directory.

## Build the installer

1. Set `PayloadDirectory` in the [build configuration](ContinuousDeliveryMainProgram/Config/installer-build.example.json). The example uses `F:/GitCode/Filigree/Output`. The build tool looks up the icon and logo by filename in this directory.
2. Edit the [product configuration](ContinuousDeliveryMainProgram/Config/InstallerProductInfo.json). Use the top-level fields for the product name, version, publisher, startup executable, and shortcuts. Configure the update service under `Updater` and the directories to preserve during uninstallation under `Uninstaller`.
3. Run the following command from the repository root.

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release
```

Building the tool copies both configuration files next to its executable. At runtime it reads the file named by `Resources.ConfigFileName` from that directory, including when a custom build configuration is supplied.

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
