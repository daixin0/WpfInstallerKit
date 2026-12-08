
using ContinuousDeliveryMainProgram;

if (args.Length > 1 || args.Any(argument => argument.StartsWith("--")))
{
    Console.Error.WriteLine("Usage: ContinuousDeliveryMainProgram [payload-directory | build-config.json]");
    Console.Error.WriteLine("With no argument, the default configuration uses F:/GitCode/Filigree/Output as the payload directory.");
    return 1;
}

try
{
    var input = args.FirstOrDefault();
    var useExample = input is null || Directory.Exists(input);
    var options = useExample ? InstallerBuildConfiguration.LoadExample(input) : InstallerBuildConfiguration.Load(input!);
    Console.WriteLine($"Build configuration: {(useExample ? "embedded example" : Path.GetFullPath(input!))}");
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
