# InstallPackageWPF

将已经编译好的 Windows 桌面程序打成一个 WPF 安装器。同一套更新器和卸载器可以用于多个产品，每个产品的名称、启动程序、更新地址和卸载设置都由一份产品配置提供。

## 准备待打包目录

在 Windows x64 上安装 .NET 10 SDK。准备一个可写的待打包目录，放入主程序及其依赖、安装图标 `install.ico` 和界面图片 `installLogo.png`。如果产品提供更新或卸载功能，把预先发布好的 `UpdateProgramWPF.exe`、`UninstallProgramWPF.exe` 及其运行依赖也放入该目录。

## 生成安装包

1. 在 [构建配置](ContinuousDeliveryMainProgram/installer-build.example.json) 中设置 `PayloadDirectory`。示例使用 `F:/GitCode/Filigree/Output`。图标和 Logo 按文件名从这个目录的根部查找。
2. 编辑 [产品配置](ContinuousDeliveryMainProgram/InstallerProductInfo.json)。顶层填写产品名称、版本、发布者、启动程序和快捷方式等共用信息。`Updater` 节点配置更新服务，`Uninstaller` 节点配置卸载时保留的目录。
3. 在仓库根目录运行：

```powershell
dotnet run --project ContinuousDeliveryMainProgram/ContinuousDeliveryMainProgram.csproj -c Release
```

默认产物是 `Output/InstallProgramWPF.exe`。构建工具只编译安装器。它先向待打包目录写入维护程序的运行时 JSON，再按过滤规则收集目录中的文件，连同产品信息和图标一起嵌入安装器。默认示例排除调试符号、日志和常见运行环境安装包。

## 安装、更新和卸载

安装器以单文件形式发布。目标电脑需要 **.NET 10 桌面运行时（x64）**，启动时 Windows 会请求管理员授权。安装界面根据实际嵌入的文件计算所需磁盘空间。业务程序自身的运行环境要求独立于安装器。

安装完成后，更新器从其 EXE 所在目录读取 `UpdaterConfig.json`，卸载器读取 `UninstallerConfig.json`。两份文件均由打包工具从产品配置生成。更新器支持 HTTP 和 HTTPS，并在启动下载的安装包前核对 SHA256。示例的更新服务地址为空，运行更新器时会提示尚未配置服务。

有关多产品配置、维护程序发布和输出目录，见[打包工具使用说明](ContinuousDeliveryMainProgram/README.md)。
