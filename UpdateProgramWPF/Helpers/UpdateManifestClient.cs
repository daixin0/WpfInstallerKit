using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ProgramConfiguration;

namespace UpdateProgramWPF.Helpers;

public sealed record UpdateFile(string path, string sha256)
{
    public string LocalPath(string root)
    {
        if (string.IsNullOrEmpty(path)) throw new InvalidDataException("更新清单包含空路径。");
        var parts = path.Replace('\\', '/').Split('/');
        if (parts[0].Equals("UpdateManifest.json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新清单包含保留路径。");
        foreach (var part in parts)
        {
            ConfigurationJson.ValidateName(part);
            if (Regex.IsMatch(part, @"^(CON|NUL|PRN|AUX|COM[1-9¹²³]|LPT[1-9¹²³])(\.|$)", RegexOptions.IgnoreCase))
                throw new InvalidDataException("更新清单包含设备路径。");
            root = Path.Combine(root, part);
            var info = new FileInfo(root);
            if (info.LinkTarget != null || (info.Attributes != (FileAttributes)(-1) && info.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                throw new InvalidDataException("更新路径包含重解析点：" + path);
        }
        return root;
    }

    public async Task<bool> MatchesAsync(string file, CancellationToken token)
    {
        if (!File.Exists(file)) return false;
        await using var input = File.OpenRead(file);
        return Convert.ToHexString(await SHA256.HashDataAsync(input, token)).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record UpdateManifest(string releaseVersion, List<UpdateFile> files);

public sealed class UpdateManifestClient(HttpClient client, string manifestUrl)
{
    private readonly Uri address = ConfigurationJson.RequireHttpOrHttps(manifestUrl);

    public async Task<(UpdateManifest Manifest, byte[] Content)> ReadAsync(string root, CancellationToken token)
    {
        var content = await client.GetByteArrayAsync(address, token);
        return (Parse(content, root), content);
    }

    internal static UpdateManifest Parse(byte[] content, string root)
    {
        using var stream = new MemoryStream(content);
        var manifest = JsonSerializer.Deserialize<UpdateManifest>(stream);
        if (manifest?.files is not { Count: > 0 } || !Version.TryParse(manifest.releaseVersion, out _))
            throw new InvalidDataException("更新清单需要 releaseVersion 和非空 files 列表。");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in manifest.files)
            if (file is null || !paths.Add(file.LocalPath(root)) || file.sha256?.Length != 64 || !file.sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("更新清单中的文件路径或 SHA256 无效。");
        foreach (var target in paths)
            for (var parent = Path.GetDirectoryName(target); parent != null; parent = Path.GetDirectoryName(parent))
                if (paths.Contains(parent)) throw new InvalidDataException("更新清单中的文件与目录冲突。");
        return manifest;
    }

    public async Task DownloadAsync(UpdateFile file, string destination, CancellationToken token)
    {
        var relative = string.Join("/", file.path.Replace('\\', '/').Split('/').Select(Uri.EscapeDataString));
        var uri = new Uri(address, "./" + relative);
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await using (var output = new FileStream(destination, FileMode.CreateNew))
            await response.Content.CopyToAsync(output, token);
        if (!await file.MatchesAsync(destination, token))
            throw new InvalidDataException("更新文件 SHA256 校验失败：" + file.path);
    }
}
