
using ContinuousDeliveryMainProgram;

if (args.Length > 1 || args.Any(argument => argument.StartsWith("--")))
{
    Console.Error.WriteLine("用法：ContinuousDeliveryMainProgram [构建配置.json]");
    Console.Error.WriteLine("省略配置时使用默认配置，待打包目录为 F:/GitCode/Filigree/Output。");
    return 1;
}

try
{
    var configurationPath = args.Length == 0 ? FindDefaultConfiguration() : args[0];
    var options = InstallerBuildConfiguration.Load(configurationPath);
    Console.WriteLine($"构建配置：{Path.GetFullPath(configurationPath)}");
    Console.WriteLine($"待打包程序目录：{options.PayloadDirectory}");
    await InstallerPackageBuilder.BuildAsync(options);
    Console.WriteLine($"安装程序已发布到：{options.GetOutputDirectory()}");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

// Find the repository's default configuration relative to the executable.
static string FindDefaultConfiguration()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        var path = Path.Combine(directory.FullName, "ContinuousDeliveryMainProgram", "installer-build.example.json");
        if (File.Exists(path))
            return path;
    }
    throw new FileNotFoundException("找不到默认构建配置 installer-build.example.json，请传入构建配置文件路径。");
}

