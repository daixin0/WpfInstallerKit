# InstallPackageWPF

InstallPackageWPF 是一个基于 .NET 10 WPF 的 Windows 安装包项目，负责把已有程序目录嵌入安装器，并提供安装、更新和卸载功能。

项目适合已经有编译输出的桌面程序。待安装程序不会在本仓库中重新编译，构建工具直接读取 `PayloadDirectory` 中的文件，将符合规则的内容写入安装器资源。

## 项目结构

| 项目 | 用途 |
| --- | --- |
| `InstallProgramWPF` | WPF 安装程序，负责选择目录、释放文件、写入安装信息和创建快捷方式 |
| `UpdateProgramWPF` | WPF 更新程序，读取产品配置并按更新服务下载新安装包 |
| `UninstallProgramWPF` | WPF 卸载程序，删除安装文件、快捷方式和注册信息 |
| `ContinuousDeliveryMainProgram` | 自动生成更新器、卸载器并构建安装包 |

安装器、更新器和卸载器均使用 .NET 10 WPF。待安装主程序可以使用其他框架和运行时，构建工具只负责打包其现有输出。

## 环境要求

- Windows x64
- .NET 10 SDK：编译项目和运行构建工具
- .NET 10 Desktop Runtime x64：运行不包含运行库的安装器、更新器和卸载器
- 待安装主程序所需的运行环境由主程序自身决定。安装器会读取主程序的 `.exe.config`，检测声明的 .NET Framework 版本；如果缺少环境，只提示用户安装，不会下载或执行环境安装包。

## 编译项目

普通编译使用 .NET SDK：

```powershell
dotnet build InstallProgramWPF/InstallProgramWPF.csproj -c Release
dotnet build UpdateProgramWPF/UpdateProgramWPF.csproj -c Release
dotnet build UninstallProgramWPF/UninstallProgramWPF.csproj -c Release
dotnet build ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release
```

安装器项目在 `.csproj` 中设置了依赖框架单文件发布参数。使用 Release 配置生成时，会自动执行发布：编译中间文件放在 `Output/Build/`，最终安装器写入 `Output/InstallProgramWPF.exe`，不创建 `Publish` 子目录。安装器不附带 .NET/WPF 运行库，目标电脑需要预先安装 .NET 10 Desktop Runtime。

如果只需要手动发布安装器，也可以执行：

```powershell
dotnet publish InstallProgramWPF/InstallProgramWPF.csproj `
  -c Release -r win-x64 --self-contained false `
  -o Output
```

## 自动构建安装包

默认配置文件是 `ContinuousDeliveryMainProgram/installer-build.example.json`。不传参数运行构建工具时，会自动查找这个配置，并使用其中的待打包目录：

```text
F:/GitCode/Filigree/Output
```

运行完整流程：

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj
```

也可以指定配置文件：

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -- `
  ContinuousDeliveryMainProgram/installer-build.example.json
```

只生成更新器和卸载器：

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -- `
  --programs-only ContinuousDeliveryMainProgram/installer-build.example.json
```

完整流程如下：

1. 按 `UninstallerConfigPath` 和 `UpdaterConfigPath` 编译更新器、卸载器，并将最终 EXE 写入待安装目录。
2. 读取待安装目录，过滤 `.pdb`、`.log` 以及环境安装包，将其余文件生成安装资源和 `ResourceFileList.json`。
3. 更新 `InstallProgramWPF.csproj` 的资源节点和图标配置。
4. 发布安装器到仓库根目录的 `Output`。

安装包输出目录由项目固定为 `$(SolutionDir)\Output`，不需要也不支持在 JSON 中配置 `OutputDirectory`。构建日志会实时输出到控制台。

## 构建配置

复制示例配置后按产品修改：

- `PayloadDirectory`：已有编译输出的待安装程序目录。
- `ConfigPath`：产品信息 JSON。
- `IconPath`：安装器、更新器和卸载器使用的 ICO 文件。
- `LogoPath`：安装界面 Logo。
- `UninstallerConfigPath`：卸载器配置；省略或设为 `null` 时不生成卸载器。
- `UpdaterConfigPath`：更新器配置；省略或设为 `null` 时不生成更新器。
- `Resources`：安装器配置文件、图标、Logo 的资源名称和扩展名过滤规则。

以下内容由代码固定，不在 JSON 中配置：安装项目路径、`UseWPF`、`OutputDirectory`、发布配置、运行时标识和 `SelfContained`。WPF 安装项目自动选择 `InstallProgramWPF`；Avalonia 示例只在仓库中存在对应安装项目时使用。

产品信息和维护程序配置位于 `ContinuousDeliveryMainProgram`：

- `InstallerProductInfo.json`：产品名称、主程序名称、安装目录、注册信息等。
- `UninstallerConfig.json`：卸载器读取的产品配置。
- `UpdaterConfig.json`：更新器读取的产品配置和更新服务地址。

当前 `UpdaterConfig.json` 的 `VersionManifestUrl` 为空，更新器会提示尚未配置更新服务。配置更新服务后，需要提供 HTTPS JSON 清单，包含版本号、安装包地址和 SHA256。

## 注意事项

- `Resources` 是安装器内部固定资源目录，`ResourceFileList.json` 是固定清单名称。
- `ManifestFileName`、`InstallTime`、安装路径和当前版本不交给用户配置。
- 安装器需要管理员权限，项目清单使用 `requireAdministrator`。
- 不要把 `Output` 中的构建产物提交到 GitHub；生成的安装 EXE 可能超过 GitHub 100 MB 单文件限制，项目已忽略该文件。
- 构建配置使用 JSONC，可以包含 `//`、`/* */` 注释和末尾逗号；未知字段会被拒绝。

## 验证

检查构建工具：

```powershell
dotnet build ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release
```

检查安装器：

```powershell
dotnet build InstallProgramWPF/InstallProgramWPF.csproj -c Release
```

生成结果位于 `Output`，运行前请确认目标电脑已经安装所需的 .NET 运行时。
