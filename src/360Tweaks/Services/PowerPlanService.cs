using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using _360Tweaks.Models;

namespace _360Tweaks.Services;

/// <summary>
/// Reads and switches Windows power schemes through powercfg.exe.
/// Each successful switch stores the previous scheme so it can be restored.
/// </summary>
public sealed class PowerPlanService
{
    private static readonly Regex PlanPattern = new(
        @"(?<guid>[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12})\s+\((?<name>[^)\r\n]+)\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex GuidPattern = new(
        @"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly SemaphoreSlim OperationLock = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _backupDirectory;
    private readonly ActivityLog _activityLog;

    public PowerPlanService(ActivityLog? activityLog = null)
    {
        _activityLog = activityLog ?? new ActivityLog();
        _backupDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "360Tweaks", "Backups", "PowerPlans");
    }

    public async Task<IReadOnlyList<PowerPlanOption>> GetPlansAsync(CancellationToken cancellationToken = default)
    {
        EnsureWindows();
        var list = await RunPowerCfgAsync(["/list"], cancellationToken);
        EnsureSuccess(list, "Could not read the available Windows power plans.");

        var activeId = await GetActivePlanIdAsync(cancellationToken);
        var plans = new List<PowerPlanOption>();
        foreach (Match match in PlanPattern.Matches(list.StandardOutput))
        {
            var id = Guid.Parse(match.Groups["guid"].Value).ToString("D");
            var name = match.Groups["name"].Value.Trim();
            if (!plans.Any(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                plans.Add(new PowerPlanOption(id, name, id.Equals(activeId, StringComparison.OrdinalIgnoreCase)));
        }

        return plans.OrderByDescending(p => p.IsActive).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public async Task<PowerPlanOperationResult> SetActivePlanAsync(string targetPlanId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(targetPlanId, out var targetGuid))
            return new PowerPlanOperationResult(false, "The selected power plan identifier is invalid.", null);

        await OperationLock.WaitAsync(cancellationToken);
        try
        {
            var plans = await GetPlansAsync(cancellationToken);
            var target = plans.FirstOrDefault(p => p.Id.Equals(targetGuid.ToString("D"), StringComparison.OrdinalIgnoreCase));
            if (target is null)
                return new PowerPlanOperationResult(false, "The selected plan is not currently available on this device.", null);

            var previousId = await GetActivePlanIdAsync(cancellationToken);
            if (previousId.Equals(target.Id, StringComparison.OrdinalIgnoreCase))
                return new PowerPlanOperationResult(true, "That power plan is already active.", null);

            var backupId = Guid.NewGuid().ToString("N");
            var backupPath = Path.Combine(_backupDirectory, $"{backupId}.json");
            var backup = new PowerPlanBackupDocument(1, backupId, DateTime.UtcNow, previousId, target.Id);
            Directory.CreateDirectory(_backupDirectory);
            var temporaryPath = backupPath + ".tmp";
            await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(backup, JsonOptions), cancellationToken);
            File.Move(temporaryPath, backupPath, overwrite: false);

            try
            {
                var result = await RunPowerCfgAsync(["/setactive", target.Id], cancellationToken);
                EnsureSuccess(result, "Windows rejected the power plan change.");
                var confirmedId = await GetActivePlanIdAsync(cancellationToken);
                if (!confirmedId.Equals(target.Id, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Windows did not confirm the requested power plan as active.");

                await _activityLog.WriteAsync("PowerPlan", "Success",
                    $"Activated {target.Name}; previous plan {previousId}; backup {backupId}", cancellationToken);
                return new PowerPlanOperationResult(true, $"'{target.Name}' is now active. Previous plan saved for rollback.", backupId);
            }
            catch (Exception applyException)
            {
                try
                {
                    var rollback = await RunPowerCfgAsync(["/setactive", previousId], cancellationToken);
                    EnsureSuccess(rollback, "Automatic power plan rollback was rejected.");
                    await _activityLog.WriteAsync("PowerPlan", "RolledBack",
                        $"Switch failed and previous plan was restored: {applyException.Message}", cancellationToken);
                }
                catch (Exception rollbackException)
                {
                    await _activityLog.WriteAsync("PowerPlan", "RollbackFailed",
                        $"Apply: {applyException.Message}; rollback: {rollbackException.Message}", cancellationToken);
                    return new PowerPlanOperationResult(false,
                        $"Power plan change failed and automatic rollback could not be confirmed. Apply: {applyException.Message}; rollback: {rollbackException.Message}. Backup: {backupId}",
                        backupId);
                }

                return new PowerPlanOperationResult(false,
                    $"Power plan change failed. The previous plan was restored: {applyException.Message}", backupId);
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or TimeoutException)
        {
            await _activityLog.WriteAsync("PowerPlan", "Failed", ex.Message, cancellationToken);
            return new PowerPlanOperationResult(false, ex.Message, null);
        }
        finally
        {
            OperationLock.Release();
        }
    }

    public async Task<PowerPlanOperationResult> RestorePreviousPlanAsync(string backupId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(backupId, "N", out _))
            return new PowerPlanOperationResult(false, "Invalid power plan backup identifier.", null);

        await OperationLock.WaitAsync(cancellationToken);
        try
        {
            var path = Path.Combine(_backupDirectory, $"{backupId}.json");
            if (!File.Exists(path))
                return new PowerPlanOperationResult(false, "The requested power plan backup could not be found.", backupId);

            var json = await File.ReadAllTextAsync(path, cancellationToken);
            var backup = JsonSerializer.Deserialize<PowerPlanBackupDocument>(json)
                ?? throw new InvalidDataException("The power plan backup is empty or invalid.");

            if (backup.SchemaVersion != 1 || backup.BackupId != backupId ||
                !Guid.TryParse(backup.PreviousPlanId, out var previousGuid))
                return new PowerPlanOperationResult(false, "The power plan backup is invalid.", backupId);

            var plans = await GetPlansAsync(cancellationToken);
            var previous = plans.FirstOrDefault(p => p.Id.Equals(previousGuid.ToString("D"), StringComparison.OrdinalIgnoreCase));
            if (previous is null)
                return new PowerPlanOperationResult(false, "The previous power plan is no longer installed on this device.", backupId);

            var result = await RunPowerCfgAsync(["/setactive", previous.Id], cancellationToken);
            EnsureSuccess(result, "Windows rejected the power plan restore.");
            var confirmedId = await GetActivePlanIdAsync(cancellationToken);
            if (!confirmedId.Equals(previous.Id, StringComparison.OrdinalIgnoreCase))
                return new PowerPlanOperationResult(false, "Windows did not confirm that the previous power plan was restored.", backupId);

            await _activityLog.WriteAsync("PowerPlanRestore", "Success",
                $"Restored {previous.Name} from backup {backupId}", cancellationToken);
            return new PowerPlanOperationResult(true, $"Restored '{previous.Name}'.", backupId);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or TimeoutException or JsonException)
        {
            await _activityLog.WriteAsync("PowerPlanRestore", "Failed", $"{backupId}: {ex.Message}", cancellationToken);
            return new PowerPlanOperationResult(false, ex.Message, backupId);
        }
        finally
        {
            OperationLock.Release();
        }
    }

    private static async Task<string> GetActivePlanIdAsync(CancellationToken cancellationToken)
    {
        var result = await RunPowerCfgAsync(["/getactivescheme"], cancellationToken);
        EnsureSuccess(result, "Could not determine the active Windows power plan.");
        var match = GuidPattern.Match(result.StandardOutput);
        if (!match.Success)
            throw new InvalidOperationException("Windows returned an unrecognised active power plan response.");
        return Guid.Parse(match.Value).ToString("D");
    }

    private static async Task<PowerCfgResult> RunPowerCfgAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };

        foreach (var argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);

        if (!process.Start())
            throw new InvalidOperationException("Windows could not start powercfg.exe.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            if (cancellationToken.IsCancellationRequested) throw;
            throw new TimeoutException("powercfg.exe did not respond within 10 seconds.");
        }

        return new PowerCfgResult(process.ExitCode, await stdoutTask, await stderrTask);
    }

    private static void EnsureSuccess(PowerCfgResult result, string message)
    {
        if (result.ExitCode != 0)
        {
            var detail = string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError;
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail) ? message : $"{message} {detail.Trim()}");
        }
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Power plan management is only available on Windows.");
    }

    private sealed record PowerCfgResult(int ExitCode, string StandardOutput, string StandardError);
}
