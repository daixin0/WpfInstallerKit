# 安装包构建工具

`ContinuousDeliveryMainProgram` 以现有程序目录为输入，生成 Windows x64 安装器。打包前准备好产品文件，构建工具会向该目录写入供更新器和卸载器读取的配置。

## 为另一个产品生成安装器

将 [installer-build.example.json](installer-build.example.json) 和 [InstallerProductInfo.json](InstallerProductInfo.json) 复制到本目录并按产品命名，例如 `installer-build.demo.json` 和 `DemoProduct.json`。将前者的 `ConfigPath` 指向后者。构建配置中的相对路径以配置文件所在目录为基准，WPF 安装模板使用其相邻目录中的 `InstallProgramWPF/InstallProgramWPF.csproj`。

| 构建字段 | 填写内容 |
| --- | --- |
| `PayloadDirectory` | 已编译好的业务程序目录，与安装项目和安装包输出目录分开 |
| `Resources.IconFileName`、`Resources.LogoFileName` | 待打包目录根部的 ICO 和 PNG 文件名 |
| `Resources.ExcludedExtensions` | 跳过的文件扩展名，示例为 `.pdb` 和 `.log` |
| `Project.AssemblyName` | 最终安装器的文件名，省略扩展名 |

从仓库根目录运行：

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release -- ContinuousDeliveryMainProgram/installer-build.demo.json
```

省略最后的配置参数会使用本目录的 WPF 示例。可以在控制台查看 MSBuild 日志。

## 准备可复用的维护程序

可单独发布维护程序一次，将生成的 EXE 复制到需要它的产品目录。以下命令从仓库根目录运行，分别生成自包含的 x64 单文件程序：

```powershell
dotnet publish UpdateProgramWPF/UpdateProgramWPF.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./Output/Tools/Updater
dotnet publish UninstallProgramWPF/UninstallProgramWPF.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./Output/Tools/Uninstaller
```

打包时，共用字段取自产品 JSON 顶层。`Updater.VersionManifestUrl` 接受 HTTP 或 HTTPS 地址，版本清单包含 `releaseVersion`、`installerFileUrl` 和 `installerFileSha256`。`Uninstaller.PreservedDirectories` 列出常规卸载时保留的一级目录。启用维护功能时需填写 `ControlPanelDisplayName`，供安装器登记安装信息。

省略某个维护节点或设为 `null` 会跳过对应 JSON 的生成。如果复用已有的待打包目录，请同步检查里面已有的 EXE 和 JSON，符合打包规则的旧文件也会进入安装包。

## 查看构建结果

- 待打包目录中的 `UpdaterConfig.json`、`UninstallerConfig.json` 随安装文件一起释放。
- `InstallProgramWPF/Resources/Payload` 保存本次收集的程序文件。`Resources/Generated` 保存图标、产品信息、资源清单和 MSBuild 配置。
- 最终 EXE 位于仓库根目录的 `Output`，安装器的编译文件位于 `InstallProgramWPF/obj/InstallerBuild`。准备好资源后，在 Visual Studio 中生成安装器项目也会触发单文件发布。
