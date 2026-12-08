
using ContinuousDeliveryMainProgram;

if (args.Length > 1 || args.Any(argument => argument.StartsWith("--")))
{
    Console.Error.WriteLine("Usage: ContinuousDeliveryMainProgram [payload-directory | build-config.json]");
    Console.Error.WriteLine("With no argument, the tool prompts for the payload directory.");
    return 1;
}

try
{
    var input = args.Length == 0 ? PromptForPayloadDirectory() : args[0];
    var useExample = args.Length == 0 || Directory.Exists(input);
    var options = useExample ? InstallerBuildConfiguration.LoadExample(input) : InstallerBuildConfiguration.Load(input);
    Console.WriteLine($"Build configuration: {(useExample ? "embedded example" : Path.GetFullPath(input))}");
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

static string PromptForPayloadDirectory()
{
    while (true)
    {
        Console.Write("Enter the payload directory: ");
        var line = Console.ReadLine() ?? throw new EndOfStreamException("No payload directory was supplied.");
        var path = line.Trim();
        if (path.Length >= 2 && path[0] == '"' && path[^1] == '"')
            path = path[1..^1];
        if (Directory.Exists(path))
            return path;
        Console.Error.WriteLine("Enter an existing directory.");
    }
}
