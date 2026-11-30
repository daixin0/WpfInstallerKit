# InstallPackageWPF

InstallPackageWPF packages a prebuilt Windows desktop application into a WPF installer. Multiple products can share the same updater and uninstaller. Each product has a single configuration file for its name, startup executable, update URL, and uninstall settings.

## Prepare the payload directory

Install the .NET 10 SDK on a Windows x64 build machine. Create a writable directory for the application executable and its dependencies. Place the installer icon (`install.ico`) and logo (`installLogo.png`) at the root of that directory. If your product supports updates or uninstallation, include the corresponding prebuilt tools (`UpdateProgramWPF.exe` and `UninstallProgramWPF.exe`) and their runtime dependencies.

## Build the installer

1. Set `PayloadDirectory` in the [build configuration](ContinuousDeliveryMainProgram/installer-build.example.json). The example uses `F:/GitCode/Filigree/Output`. The build tool looks up the icon and logo by filename in this directory.
2. Edit the [product configuration](ContinuousDeliveryMainProgram/InstallerProductInfo.json). Use the top-level fields for the product name, version, publisher, startup executable, and shortcuts. Configure the update service under `Updater` and the directories to preserve during uninstallation under `Uninstaller`.
3. Run the following command from the repository root.

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release
```

The default output is `Output/InstallProgramWPF.exe`. The build tool compiles only the installer. It writes the updater and uninstaller configuration files to the payload directory, applies the file filters, and embeds the selected files, product information, and icon in the installer. The example excludes debug symbols, logs, and common runtime installers.

## Installation, updates, and uninstallation

The installer ships as a single executable and requires the **.NET 10 Desktop Runtime (x64)** on the target machine. Windows requests administrator privileges at startup. The installer calculates the required disk space from the sizes of the embedded files. The application you package has its own runtime requirements.

After installation, the updater reads `UpdaterConfig.json` and the uninstaller reads `UninstallerConfig.json` from the directory containing their executables. The build tool generates both files from the product configuration. The updater supports HTTP and HTTPS and verifies the downloaded installer's SHA-256 hash before launching it. The example leaves the update URL empty, so the updater displays a message that the service has yet to be configured.

For instructions on configuring multiple products, publishing the maintenance tools, and locating build outputs, see the [build tool guide (Chinese)](ContinuousDeliveryMainProgram/README.md).
