using InstallProgramWPF.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace InstallProgramWPF.Helpers
{
    public class ResourceFileHelper
    {
        public static long GetRequiredDiskBytes()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var manifest = assembly.GetManifestResourceStream("InstallProgramWPF.ResourceFileList.json")
                ?? throw new InvalidDataException("The installation manifest is missing. Rebuild the installer.");
            using var reader = new StreamReader(manifest);
            var files = JsonHelper.Deserialize<List<FileData>>(reader.ReadToEnd());
            long total = 0;
            foreach (var file in files)
            {
                using var stream = assembly.GetManifestResourceStream("InstallProgramWPF.Resources." + file.ResourceName)
                    ?? throw new InvalidDataException("Missing installation file: " + file.FilePath);
                total = checked(total + stream.Length);
            }
            return total;
        }

        public static Stream? OpenPayloadFile(string relativePath)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var manifest = assembly.GetManifestResourceStream("InstallProgramWPF.ResourceFileList.json")
                ?? throw new InvalidDataException("The installation manifest is missing.");
            using var reader = new StreamReader(manifest);
            var file = JsonHelper.Deserialize<List<FileData>>(reader.ReadToEnd()).FirstOrDefault(item =>
                item.FilePath.Replace('\\', '/').Equals(relativePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));
            return file is null ? null : assembly.GetManifestResourceStream("InstallProgramWPF.Resources." + file.ResourceName);
        }

        public void CopyAllFile(string targetPath, Action<int> progress)
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var manifest = assembly.GetManifestResourceStream("InstallProgramWPF.ResourceFileList.json")
                ?? throw new InvalidDataException("The installation manifest is missing.");
            using var reader = new StreamReader(manifest);
            var files = JsonHelper.Deserialize<List<FileData>>(reader.ReadToEnd());
            for (var i = 0; i < files.Count; i++)
            {
                var file = files[i];
                using var input = assembly.GetManifestResourceStream("InstallProgramWPF.Resources." + file.ResourceName)
                    ?? throw new InvalidDataException("Missing installation file: " + file.FilePath);
                var destination = Path.Combine(targetPath, file.FilePath);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using (var output = File.Create(destination))
                    input.CopyTo(output);
                progress(40 + 40 * (i + 1) / files.Count);
            }
        }
    }
}
