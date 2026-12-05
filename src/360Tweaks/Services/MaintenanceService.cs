using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text.Json;
using Microsoft.Win32;

namespace _360Tweaks.Services;

public sealed record StartupEntry(string Name, string Command, string RegistryPath, string ValueName, bool CanManage);
public sealed record CleanupPreview(int FileCount, long Bytes, string Folder);
public sealed record ToolResult(bool Success, string Message, string Output = "");

/// <summary>Conservative Windows maintenance helpers. Destructive actions are limited to user-owned locations.</summary>
public sealed class MaintenanceService
{
    private static readonly string StartupBackupPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "360Tweaks", "Backups", "Startup", "startup-backups.json");

    private static readonly string[] StartupRunKeys =
    [
        @"Software\Microsoft\Windows\CurrentVersion\Run",
        @"Software\Microsoft\Windows\CurrentVersion\RunOnce"
    ];

    public IReadOnlyList<StartupEntry> GetStartupEntries()
    {
        EnsureWindows();
        var entries = new List<StartupEntry>();
        foreach (var path in StartupRunKeys)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(path, writable: false);
                if (key is null) continue;
                foreach (var name in key.GetValueNames())
                {
                    var command = Convert.ToString(key.GetValue(name), System.Globalization.CultureInfo.InvariantCulture) ?? "";
                    entries.Add(new StartupEntry(name, command, path, name, true));
                }
            }
            catch (SecurityException) { }
            catch (UnauthorizedAccessException) { }
        }
        return entries.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public ToolResult DisableStartupEntry(StartupEntry entry)
    {
        if (!entry.CanManage || !StartupRunKeys.Contains(entry.RegistryPath, StringComparer.Ordinal))
            return new(false, "This startup entry is not eligible for user-level management.");
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(entry.RegistryPath, writable: true);
            if (key is null) return new(false, "The startup registry key no longer exists.");
            var current = key.GetValue(entry.ValueName);
            if (current is null) return new(false, "The startup entry no longer exists.");
            var backups = ReadStartupBackups();
            backups.RemoveAll(x => x.RegistryPath == entry.RegistryPath && x.ValueName == entry.ValueName);
            backups.Add(new StartupBackup(entry.RegistryPath, entry.ValueName, current.ToString() ?? "", key.GetValueKind(entry.ValueName).ToString()));
            Directory.CreateDirectory(Path.GetDirectoryName(StartupBackupPath)!);
            var temp = StartupBackupPath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(backups, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, StartupBackupPath, true);
            key.DeleteValue(entry.ValueName, throwOnMissingValue: false);
            return new(true, $"Disabled '{entry.Name}'. A backup was saved so it can be restored.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return new(false, ex.Message);
        }
    }

    public IReadOnlyList<string> GetDisabledStartupEntries() =>
        ReadStartupBackups().Select(x => x.ValueName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToArray();

    public ToolResult RestoreStartupEntry(string name)
    {
        try
        {
            var backups = ReadStartupBackups();
            var backup = backups.LastOrDefault(x => x.ValueName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (backup is null) return new(false, "No saved startup backup was found for that entry.");
            if (!StartupRunKeys.Contains(backup.RegistryPath, StringComparer.Ordinal))
                return new(false, "The backup points to an unsupported registry location.");
            using var key = Registry.CurrentUser.CreateSubKey(backup.RegistryPath, writable: true);
            if (key is null) return new(false, "Could not open the startup registry key.");
            var kind = Enum.TryParse<RegistryValueKind>(backup.Kind, out var parsedKind) ? parsedKind : RegistryValueKind.String;
            key.SetValue(backup.ValueName, backup.Command, kind);
            backups.Remove(backup);
            File.WriteAllText(StartupBackupPath, JsonSerializer.Serialize(backups, new JsonSerializerOptions { WriteIndented = true }));
            return new(true, $"Restored '{name}' to startup.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return new(false, ex.Message);
        }
    }

    public CleanupPreview PreviewUserTempCleanup()
    {
        EnsureWindows();
        var folder = Path.GetFullPath(Path.GetTempPath());
        var cutoff = DateTime.UtcNow.AddHours(-24);
        long bytes = 0;
        var count = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.LastWriteTimeUtc >= cutoff) continue;
                    count++;
                    bytes += info.Length;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return new CleanupPreview(count, bytes, folder);
    }

    public ToolResult CleanUserTempFiles()
    {
        var preview = PreviewUserTempCleanup();
        var cutoff = DateTime.UtcNow.AddHours(-24);
        var deleted = 0;
        long bytes = 0;
        foreach (var file in Directory.EnumerateFiles(preview.Folder, "*", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var info = new FileInfo(file);
                if (info.LastWriteTimeUtc >= cutoff) continue;
                var length = info.Length;
                info.Delete();
                deleted++;
                bytes += length;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return new(true, $"Removed {deleted} temporary files ({FormatBytes(bytes)}). Files in use or inaccessible were skipped.");
    }

    public async Task<ToolResult> FlushDnsAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        var result = await RunProcessAsync("ipconfig.exe", ["/flushdns"], TimeSpan.FromSeconds(15), cancellationToken);
        return result.ExitCode == 0
            ? new(true, "Windows DNS resolver cache was successfully flushed.", result.Output)
            : new(false, "DNS cache flush failed.", result.Output);
    }

    public async Task<ToolResult> GetProblemDevicesAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        var result = await RunProcessAsync("pnputil.exe", ["/enum-devices", "/problem"], TimeSpan.FromSeconds(20), cancellationToken);
        return result.ExitCode == 0
            ? new(true, "Windows Plug and Play reported the following devices with problems.", result.Output)
            : new(false, "Could not query problem devices with pnputil.", result.Output);
    }

    public async Task<ToolResult> GetServiceInventoryAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        const string script = "Get-CimInstance Win32_Service | Select-Object Name,DisplayName,State,StartMode | Sort-Object DisplayName | ConvertTo-Json -Compress";
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        var result = await RunProcessAsync("powershell.exe", ["-NoProfile", "-NonInteractive", "-EncodedCommand", encoded],
            TimeSpan.FromSeconds(25), cancellationToken);
        return result.ExitCode == 0
            ? new(true, "Service inventory read successfully. No service settings were changed.", result.Output)
            : new(false, "Could not read the Windows service inventory.", result.Output);
    }

    public async Task<ToolResult> GetInstalledAppsAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        const string script = "Get-AppxPackage | Select-Object Name,PackageFullName | Sort-Object Name | ConvertTo-Json -Compress";
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        var result = await RunProcessAsync("powershell.exe", ["-NoProfile", "-NonInteractive", "-EncodedCommand", encoded],
            TimeSpan.FromSeconds(25), cancellationToken);
        return result.ExitCode == 0
            ? new(true, "Installed app inventory read successfully. Nothing was uninstalled.", result.Output)
            : new(false, "Could not read installed app packages.", result.Output);
    }

    public async Task<ToolResult> RemoveInstalledAppAsync(string packageFullName, CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        if (string.IsNullOrWhiteSpace(packageFullName) ||
            !System.Text.RegularExpressions.Regex.IsMatch(packageFullName, @"^[A-Za-z0-9._-]+$"))
            return new(false, "The selected package identifier is invalid.");
        var script = $"$pkg = Get-AppxPackage | Where-Object {{ $_.PackageFullName -eq '{packageFullName}' }}; if ($null -eq $pkg) {{ throw 'Package not found for this user.' }}; $pkg | Remove-AppxPackage -ErrorAction Stop; 'Removed package for the current user.'";
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
        var result = await RunProcessAsync("powershell.exe", ["-NoProfile", "-NonInteractive", "-EncodedCommand", encoded],
            TimeSpan.FromSeconds(45), cancellationToken);
        return result.ExitCode == 0
            ? new(true, $"Uninstalled '{packageFullName}' for the current Windows user.", result.Output)
            : new(false, $"Could not uninstall '{packageFullName}'.", result.Output);
    }

    public async Task<ToolResult> RunCpuBenchmarkAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        var result = await RunProcessAsync("winsat.exe", ["cpu", "-compression"], TimeSpan.FromMinutes(2), cancellationToken);
        return result.ExitCode == 0
            ? new(true, "Windows CPU compression assessment completed. Compare results on the same PC under similar conditions.", result.Output)
            : new(false, "The Windows CPU assessment did not complete.", result.Output);
    }

    public ToolResult CreateSystemRestorePoint()
    {
        EnsureWindows();
        try
        {
            var script = "Checkpoint-Computer -Description '360 Tweaks restore point' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop";
            var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            Process.Start(new ProcessStartInfo("powershell.exe")
            {
                Arguments = "-NoProfile -EncodedCommand " + encoded,
                UseShellExecute = true,
                Verb = "runas"
            });
            return new(true, "Windows System Restore was launched with administrator approval. Check the elevated PowerShell window for completion or errors.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new(false, "Administrator approval was cancelled. No restore point was created.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new(false, ex.Message);
        }
    }

    public ToolResult OpenSystemProtection()
    {
        EnsureWindows();
        try
        {
            Process.Start(new ProcessStartInfo("SystemPropertiesProtection.exe") { UseShellExecute = true });
            return new(true, "System Protection settings opened. Restore point creation requires protection to be enabled for the system drive.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new(false, ex.Message);
        }
    }

    public ToolResult OpenWindowsGameMode()
    {
        EnsureWindows();
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:gaming-gamemode") { UseShellExecute = true });
            return new(true, "Windows Gaming settings opened. Review Game Mode on this device.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new(false, ex.Message);
        }
    }

    public ToolResult LaunchElevatedRepair(string arguments)
    {
        EnsureWindows();
        if (arguments is not (" /scannow" or " /Online /Cleanup-Image /RestoreHealth"))
            return new(false, "The requested repair command is not on the approved list.");
        try
        {
            var start = new ProcessStartInfo("cmd.exe")
            {
                Arguments = "/k " + (arguments.StartsWith(" /scannow", StringComparison.Ordinal)
                    ? "sfc.exe /scannow"
                    : "DISM.exe /Online /Cleanup-Image /RestoreHealth"),
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(start);
            return new(true, "An elevated Windows repair console was opened. Keep the window open until the scan finishes.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new(false, "Administrator approval was cancelled. No repair command was started.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new(false, ex.Message);
        }
    }

    public ToolResult OpenDeviceManager()
    {
        EnsureWindows();
        try
        {
            Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true });
            return new(true, "Device Manager opened. Use Windows Update or the hardware manufacturer's official support page for driver updates.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return new(false, ex.Message);
        }
    }

    private static List<StartupBackup> ReadStartupBackups()
    {
        if (!File.Exists(StartupBackupPath)) return [];
        try { return JsonSerializer.Deserialize<List<StartupBackup>>(File.ReadAllText(StartupBackupPath)) ?? []; }
        catch (JsonException) { return []; }
    }

    private static async Task<ProcessResult> RunProcessAsync(string fileName, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo
        {
            FileName = fileName, UseShellExecute = false, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true
        }};
        foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
        if (!process.Start()) return new(-1, "Could not start the requested Windows utility.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try { await process.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { }
            if (cancellationToken.IsCancellationRequested) throw;
            return new(-1, $"Timed out after {timeout.TotalSeconds:N0} seconds.");
        }
        var output = (await stdout) + Environment.NewLine + (await stderr);
        return new(process.ExitCode, output.Trim());
    }

    private static string FormatBytes(long bytes) => bytes >= 1024L * 1024 * 1024
        ? $"{bytes / 1024d / 1024 / 1024:N2} GB"
        : bytes >= 1024L * 1024 ? $"{bytes / 1024d / 1024:N1} MB" : $"{bytes:N0} bytes";

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This tool is only available on Windows.");
    }

    private sealed record StartupBackup(string RegistryPath, string ValueName, string Command, string Kind);
    private sealed record ProcessResult(int ExitCode, string Output);
}
