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

## 维护程序的构建顺序

构建工具先将卸载器和更新器分别发布为依赖 .NET 10 桌面运行时的单文件 EXE，再复制到待打包目录。各程序的 .deps.json 和 .runtimeconfig.json 已嵌入 EXE。打包工具会清理待打包目录中这两个程序以前生成的同名配置文件，然后收集安装资源并发布安装器。

## 发布增量更新

先从 `InstallProgramWPF/Resources/Payload` 按相对路径上传清单中列出的文件，再将 `Output/UpdateManifest.json` 发布到 `Updater.VersionManifestUrl` 指定的 HTTP 或 HTTPS 地址。

清单包含 `releaseVersion` 和 `files`，每项包含 `path` 和 `sha256`。安装器同时释放同一份 UpdateManifest.json。版本、本地清单或实际文件有差异时会提示更新。确认后，更新器只下载缺失或哈希不同的文件，只删除旧本地清单中存在而服务端已移除的文件，保留两份清单均未列出的文件，并逐字节同步本地清单。旧版安装缺少本地清单时，首次同步只补齐或替换服务端清单中的文件。更新器从安装目录旁的工作副本运行，以便替换自身。`Uninstaller.PreservedDirectories` 指定常规卸载保留的一级目录。启用维护功能时须填写 `ControlPanelDisplayName`。

省略某个维护节点或设为 `null` 会跳过对应 JSON 的生成。如果复用已有的待打包目录，请同步检查里面已有的 EXE 和 JSON，符合打包规则的旧文件也会进入安装包。

## 查看构建结果

- 待打包目录中的 `UpdaterConfig.json`、`UninstallerConfig.json` 随安装文件一起释放。
- `InstallProgramWPF/Resources/Payload` 保存本次收集的程序文件。`Resources/Generated` 保存图标、产品信息、资源清单和 MSBuild 配置。
- 最终 EXE 位于仓库根目录的 `Output`，安装器的编译文件位于 `InstallProgramWPF/obj/InstallerBuild`。准备好资源后，在 Visual Studio 中生成安装器项目也会触发单文件发布。
