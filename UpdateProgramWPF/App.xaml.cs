using UpdateProgramWPF.Helpers;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace UpdateProgramWPF
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        internal const string WorkerDirectory = ".update-worker";
        private static readonly System.IO.DirectoryInfo ExecutableDirectory = new(AppContext.BaseDirectory);
        private static bool IsWorker { get; set; }
        internal static string InstallDirectory => IsWorker
            ? System.IO.Path.Combine(ExecutableDirectory.Parent!.FullName, ExecutableDirectory.Name[..^WorkerDirectory.Length])
            : ExecutableDirectory.FullName;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            try
            {
                IsWorker = e.Args.Length == 2 && e.Args[0] == "--worker" &&
                    ExecutableDirectory.Name.EndsWith(WorkerDirectory, StringComparison.OrdinalIgnoreCase);
                _ = LocalUpdateTesting.Configuration;
                if (!IsWorker && LocalUpdateTesting.Configuration.VersionManifestUrl.Length > 0)
                {
                    // Run outside the payload paths so the installed updater can be replaced.
                    LocalUpdateTesting.SelectRegedit();
                    var install = System.IO.Path.TrimEndingDirectorySeparator(InstallDirectory);
                    if (System.IO.Directory.GetParent(install) is null) throw new System.IO.IOException("安装目录不能是磁盘根目录。");
                    var cache = System.IO.Directory.CreateDirectory(install + WorkerDirectory);
                    if (cache.Attributes.HasFlag(System.IO.FileAttributes.ReparsePoint))
                        throw new System.IO.IOException("更新工作目录无效。");
                    var worker = System.IO.Path.Combine(cache.FullName, "UpdateProgramWPF.exe");
                    if (System.IO.File.Exists(worker) && System.IO.File.GetAttributes(worker).HasFlag(System.IO.FileAttributes.ReparsePoint))
                        throw new System.IO.IOException("更新工作文件无效。");
                    System.IO.File.Copy(Environment.ProcessPath!, worker, true);
                    var start = new System.Diagnostics.ProcessStartInfo(worker) { UseShellExecute = false };
                    start.ArgumentList.Add("--worker");
                    start.ArgumentList.Add(Environment.ProcessId.ToString());
                    System.Diagnostics.Process.Start(start);
                    Shutdown();
                    return;
                }
                if (IsWorker && int.TryParse(e.Args[1], out var parentId))
                {
                    try
                    {
                        using var parent = System.Diagnostics.Process.GetProcessById(parentId);
                        if (!parent.WaitForExit(10000)) throw new TimeoutException("等待原更新程序退出超时。");
                    }
                    catch (ArgumentException) { /* The launcher has already exited. */ }
                }
                MainWindow window = new MainWindow();
                window.ShowDialog();
            }
            catch (Exception exception)
            {
                MessageBox.Show(exception.GetBaseException().Message, "更新程序配置错误");
                Shutdown(1);
            }
        }
    }
}
