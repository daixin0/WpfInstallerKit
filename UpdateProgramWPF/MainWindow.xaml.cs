using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using UpdateProgramWPF.Helpers;
using UpdateProgramWPF.WindowsBase;

namespace UpdateProgramWPF;

public partial class MainWindow : ChildWindow
{
    private readonly CancellationTokenSource cancellation = new();
    private bool started;
    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        Title = "Update " + ProductDisplayName;
        Closed += (_, _) => cancellation.Cancel();
    }

    public string ProductDisplayName => LocalUpdateTesting.Configuration.DisplayName;
    private int installProgress;
    public int InstallProgress { get => installProgress; set => Set(ref installProgress, value); }
    private bool isVisiableProgress;
    public bool IsVisiableProgress { get => isVisiableProgress; set => Set(ref isVisiableProgress, value); }
    private string currentVersion = "";
    public string CurrentVersion { get => currentVersion; set => Set(ref currentVersion, value); }
    private string updateDateTime = "";
    public string UpdateDateTime { get => updateDateTime; set => Set(ref updateDateTime, value); }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (started) return;
        started = true;
        var config = LocalUpdateTesting.Configuration;
        if (string.IsNullOrWhiteSpace(config.VersionManifestUrl))
        {
            MessageBox.Show(this, "No update service is configured. Set VersionManifestUrl in UpdaterConfig.json.", "Software update");
            return;
        }
        string? stage = null;
        bool keepBackups = false;
        try
        {
            LocalUpdateTesting.SelectRegedit();
            CurrentVersion = LocalUpdateTesting.Version;
            UpdateDateTime = LocalUpdateTesting.UpdateDate;
            if (!Version.TryParse(CurrentVersion, out var installedVersion))
                throw new InvalidDataException("The installed version number is invalid.");
            IsVisiableProgress = true;
            InstallProgress = 10;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(config.RequestTimeoutSeconds));
            // Only access URLs specified in the configuration or update manifest.
            using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(LocalUpdateTesting.InstallPath));
            if (Directory.GetParent(root) is null || File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException("Invalid installation directory.");
            using var updateLock = new FileStream(Path.Combine(AppContext.BaseDirectory, "update.lock"),
                FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            var updates = new UpdateManifestClient(client, config.VersionManifestUrl);
            var (manifest, content) = await updates.ReadAsync(root, timeout.Token);
            timeout.CancelAfter(Timeout.InfiniteTimeSpan);
            var changes = new List<UpdateFile>();
            foreach (var file in manifest.files)
                if (!await file.MatchesAsync(file.LocalPath(root), cancellation.Token)) changes.Add(file);
            var manifestPath = Path.Combine(root, "UpdateManifest.json");
            var localInfo = new FileInfo(manifestPath);
            if (localInfo.LinkTarget != null || (localInfo.Exists && localInfo.Attributes.HasFlag(FileAttributes.ReparsePoint)) || Directory.Exists(manifestPath))
                throw new InvalidDataException("Invalid local update manifest path.");
            var localContent = localInfo.Exists ? await File.ReadAllBytesAsync(manifestPath, cancellation.Token) : null;
            var expected = manifest.files.Select(file => file.LocalPath(root))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var retired = localContent is null ? [] : UpdateManifestClient.Parse(localContent, root).files
                .Select(file => file.LocalPath(root)).Where(path => !expected.Contains(path)).ToArray();
            var extras = retired.Where(File.Exists).ToList();
            var writeManifest = localContent is null || !localContent.SequenceEqual(content);
            if (Version.Parse(manifest.releaseVersion) == installedVersion && changes.Count == 0 && extras.Count == 0 && !writeManifest)
            {
                InstallProgress = 100;
                MessageBox.Show(this, "You already have the latest version.", "Software update");
                return;
            }
            if (MessageBox.Show(this, $"Update to {manifest.releaseVersion}? This will download {changes.Count} files, remove {extras.Count} retired files, and synchronize the local manifest.",
                    "Confirm update", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            var running = Process.GetProcessesByName(config.MainProgram);
            try
            {
                if (running.Length > 0)
                    throw new InvalidOperationException($"Close {ProductDisplayName} and run the updater again.");
            }
            finally { foreach (var process in running) process.Dispose(); }
            stage = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"))).FullName;
            for (var i = 0; i < changes.Count; i++)
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(config.RequestTimeoutSeconds));
                await updates.DownloadAsync(changes[i], Path.Combine(stage, i.ToString()), timeout.Token);
                InstallProgress = 20 + 60 * (i + 1) / changes.Count;
            }
            cancellation.Token.ThrowIfCancellationRequested();
            var undo = new Stack<Action>();
            try
            {
                foreach (var extra in extras)
                {
                    var saved = Path.Combine(stage, Guid.NewGuid().ToString("N"));
                    File.Move(extra, saved);
                    undo.Push(() => File.Move(saved, extra));
                }
                var replacements = changes.Select((file, i) => (file.LocalPath(root), Path.Combine(stage, i.ToString()))).ToList();
                if (writeManifest)
                {
                    var stagedManifest = Path.Combine(stage, "manifest");
                    File.WriteAllBytes(stagedManifest, content);
                    replacements.Add((manifestPath, stagedManifest));
                }
                foreach (var (target, source) in replacements)
                {
                    if (Directory.Exists(target))
                    {
                        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { target };
                        foreach (var oldPath in retired.Where(path => path.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                            for (var dir = Path.GetDirectoryName(oldPath)!; dir.Length > target.Length; dir = Path.GetDirectoryName(dir)!)
                                directories.Add(dir);
                        foreach (var dir in directories.Where(Directory.Exists).OrderByDescending(path => path.Length))
                        {
                            Directory.Delete(dir);
                            undo.Push(() => Directory.CreateDirectory(dir));
                        }
                    }
                    var missing = new Stack<string>();
                    for (var dir = Path.GetDirectoryName(target)!; !Directory.Exists(dir); dir = Path.GetDirectoryName(dir)!)
                        missing.Push(dir);
                    foreach (var dir in missing)
                    {
                        Directory.CreateDirectory(dir);
                        undo.Push(() => Directory.Delete(dir));
                    }
                    string? backup = null;
                    if (File.Exists(target))
                    {
                        backup = source + ".bak";
                        File.Replace(source, target, backup);
                    }
                    else File.Move(source, target);
                    undo.Push(() => { if (backup is null) File.Delete(target); else File.Move(backup, target, true); });
                }
                if (retired.Any(File.Exists) || !File.ReadAllBytes(manifestPath).SequenceEqual(content))
                    throw new IOException("The installation directory changed during the update.");
                foreach (var file in manifest.files)
                    if (!await file.MatchesAsync(file.LocalPath(root), cancellation.Token))
                        throw new IOException("Post-update verification failed: " + file.path);
                LocalUpdateTesting.RecordVersion(manifest.releaseVersion);
            }
            catch
            {
                keepBackups = true;
                foreach (var restore in undo) restore();
                keepBackups = false;
                throw;
            }
            InstallProgress = 100;
            MessageBox.Show(this, "Update complete.", "Software update");
            Close();
        }
        catch (OperationCanceledException)
        {
            if (!cancellation.IsCancellationRequested) MessageBox.Show(this, "The update request timed out. Try again later.", "Software update");
        }
        catch (Exception exception)
        {
            if (!cancellation.IsCancellationRequested) MessageBox.Show(this, exception.Message, "Update failed");
        }
        finally
        {
            IsVisiableProgress = false;
            if (stage is not null && !keepBackups && Directory.Exists(stage)) Directory.Delete(stage, true);
        }
    }

}
