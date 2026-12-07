
using ContinuousDeliveryMainProgram;

if (args.Length > 1 || args.Any(argument => argument.StartsWith("--")))
{
    Console.Error.WriteLine("Usage: ContinuousDeliveryMainProgram [build-config.json]");
    Console.Error.WriteLine("With no argument, the default configuration uses F:/GitCode/Filigree/Output as the payload directory.");
    return 1;
}

try
{
    var configurationPath = args.Length == 0 ? Path.Combine(AppContext.BaseDirectory, "installer-build.example.json") : args[0];
    var options = InstallerBuildConfiguration.Load(configurationPath);
    Console.WriteLine($"Build configuration: {Path.GetFullPath(configurationPath)}");
    Console.WriteLine($"Payload directory: {options.PayloadDirectory}");
    await InstallerPackageBuilder.BuildAsync(options);
    Console.WriteLine($"Installer published to {options.GetOutputDirectory()}");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
