using System.IO;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using _360Tweaks.Models;

namespace _360Tweaks.Services;

/// <summary>
/// Performs one-value registry transactions with a persisted pre-change backup.
/// Requests are expected to come from the curated application catalogue, not arbitrary user input.
/// </summary>
public sealed class RegistryChangeService
{
    private static readonly SemaphoreSlim TransactionLock = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _backupDirectory;
    private readonly ActivityLog _activityLog;

    public RegistryChangeService(ActivityLog? activityLog = null)
    {
        _activityLog = activityLog ?? new ActivityLog();
        _backupDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "360Tweaks", "Backups", "Registry");
    }

    public RegistryChangePreview Preview(RegistryChangeRequest request)
    {
        var validation = Validate(request);
        if (validation is not null)
            return new RegistryChangePreview(false, validation, "Unavailable", "Unavailable", false, "Blocked");

        try
        {
            var current = ReadCurrent(request, out _, out _);
            var isAdminRequired = request.Hive == RegistryHiveTarget.LocalMachine;
            return new RegistryChangePreview(
                true,
                "Preview only. No registry changes have been made.",
                FormatValue(current),
                FormatValue(request.DesiredValue),
                isAdminRequired,
                "Review before applying");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return new RegistryChangePreview(false, $"Cannot inspect this registry location: {ex.Message}",
                "Unavailable", FormatValue(request.DesiredValue), request.Hive == RegistryHiveTarget.LocalMachine, "Blocked");
        }
    }

    public async Task<RegistryChangeResult> ApplyAsync(RegistryChangeRequest request, CancellationToken cancellationToken = default)
    {
        var validation = Validate(request);
        if (validation is not null)
            return new RegistryChangeResult(false, validation, null, null);

        if (request.Hive == RegistryHiveTarget.LocalMachine && !IsAdministrator())
            return new RegistryChangeResult(false, "Administrator permission is required for this machine-wide change.", null, null);

        await TransactionLock.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var originalValue = ReadCurrent(request, out var keyExisted, out var valueExisted);
            var originalKind = valueExisted ? ReadKind(request) : (RegistryValueKind?)null;
            var backupId = Guid.NewGuid().ToString("N");
            var backupPath = Path.Combine(_backupDirectory, $"{backupId}.json");

            var backup = new RegistryBackupDocument(
                1,
                backupId,
                DateTime.UtcNow,
                request.Hive,
                request.SubKey,
                request.ValueName,
                keyExisted,
                valueExisted,
                originalKind?.ToString(),
                valueExisted ? JsonSerializer.SerializeToElement(originalValue, originalValue!.GetType()) : null,
                request.Name);

            Directory.CreateDirectory(_backupDirectory);
            var temporaryPath = backupPath + ".tmp";
            await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(backup, JsonOptions), cancellationToken);
            File.Move(temporaryPath, backupPath, overwrite: false);

            try
            {
                using var baseKey = OpenBaseKey(request.Hive);
                using var key = baseKey.CreateSubKey(request.SubKey, writable: true)
                    ?? throw new InvalidOperationException("Windows did not provide a writable registry key.");
                key.SetValue(request.ValueName, request.DesiredValue, request.ValueKind);

                var verified = ReadCurrent(request, out _, out var nowExists);
                if (!nowExists || !ValuesEqual(verified, request.DesiredValue))
                    throw new InvalidOperationException("Windows did not retain the requested registry value.");

                await _activityLog.WriteAsync("RegistryChange", "Success",
                    $"{request.Name} applied. Backup: {backupId}", cancellationToken);

                return new RegistryChangeResult(true, "Change applied and verified. Original value backed up.", backupId, backupPath);
            }
            catch (Exception applyException)
            {
                try
                {
                    RestoreBackup(backup);
                    await _activityLog.WriteAsync("RegistryChange", "RolledBack",
                        $"{request.Name} failed and the original value was restored: {applyException.Message}", cancellationToken);
                }
                catch (Exception rollbackException)
                {
                    await _activityLog.WriteAsync("RegistryChange", "RollbackFailed",
                        $"{request.Name}: apply error: {applyException.Message}; rollback error: {rollbackException.Message}", cancellationToken);
                    return new RegistryChangeResult(false,
                        $"Apply failed and automatic rollback also failed. Keep backup {backupId}. Apply: {applyException.Message}. Rollback: {rollbackException.Message}",
                        backupId, backupPath);
                }

                return new RegistryChangeResult(false,
                    $"Apply failed. The original value was restored. Details: {applyException.Message}", backupId, backupPath);
            }
        }
        catch (OperationCanceledException)
        {
            return new RegistryChangeResult(false, "Operation was cancelled before the registry change completed.", null, null);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or InvalidOperationException)
        {
            await _activityLog.WriteAsync("RegistryChange", "Failed", $"{request.Name}: {ex.Message}", cancellationToken);
            return new RegistryChangeResult(false, ex.Message, null, null);
        }
        finally
        {
            TransactionLock.Release();
        }
    }

    public async Task<RegistryChangeResult> RevertAsync(string backupId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParseExact(backupId, "N", out _))
            return new RegistryChangeResult(false, "Invalid backup identifier.", null, null);

        await TransactionLock.WaitAsync(cancellationToken);
        try
        {
            var path = Path.Combine(_backupDirectory, $"{backupId}.json");
            if (!File.Exists(path))
                return new RegistryChangeResult(false, "The requested backup could not be found.", backupId, null);

            var json = await File.ReadAllTextAsync(path, cancellationToken);
            var backup = JsonSerializer.Deserialize<RegistryBackupDocument>(json)
                ?? throw new InvalidDataException("The backup file is empty or invalid.");

            if (backup.SchemaVersion != 1 || backup.BackupId != backupId)
                return new RegistryChangeResult(false, "The backup format or identifier is invalid.", backupId, path);

            if (backup.Hive == RegistryHiveTarget.LocalMachine && !IsAdministrator())
                return new RegistryChangeResult(false, "Administrator permission is required to restore this machine-wide value.", backupId, path);

            RestoreBackup(backup);
            await _activityLog.WriteAsync("RegistryRevert", "Success", $"Restored {backup.ChangeName} from backup {backupId}", cancellationToken);
            return new RegistryChangeResult(true, "Original registry value restored and verified.", backupId, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException or JsonException)
        {
            await _activityLog.WriteAsync("RegistryRevert", "Failed", $"{backupId}: {ex.Message}", cancellationToken);
            return new RegistryChangeResult(false, ex.Message, backupId, null);
        }
        finally
        {
            TransactionLock.Release();
        }
    }

    private static string? Validate(RegistryChangeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Description))
            return "A tweak name and description are required.";
        if (string.IsNullOrWhiteSpace(request.SubKey) || request.SubKey.StartsWith('\\') ||
            request.SubKey.StartsWith('/') || request.SubKey.EndsWith('\\') ||
            request.SubKey.Split('\\').Any(part => string.IsNullOrWhiteSpace(part) || part is "." or "..") ||
            request.SubKey.Contains('/'))
            return "The registry subkey path is invalid.";
        if (string.IsNullOrWhiteSpace(request.ValueName) || request.ValueName.Length > 255)
            return "A valid registry value name is required.";
        if (request.ValueKind is RegistryValueKind.None or RegistryValueKind.Unknown)
            return "This registry value type is not supported.";
        if (!IsValueTypeValid(request.ValueKind, request.DesiredValue))
            return $"The proposed value does not match registry type {request.ValueKind}.";
        if (request.Hive == RegistryHiveTarget.LocalMachine && IsProtectedMachinePath(request.SubKey))
            return "This registry location is protected from automated changes.";
        return null;
    }

    private static bool IsValueTypeValid(RegistryValueKind kind, object value) => kind switch
    {
        RegistryValueKind.String or RegistryValueKind.ExpandString => value is string,
        RegistryValueKind.DWord => value is int,
        RegistryValueKind.QWord => value is long,
        RegistryValueKind.Binary => value is byte[],
        RegistryValueKind.MultiString => value is string[],
        _ => false
    };

    private static bool IsProtectedMachinePath(string path)
    {
        var normalized = path.Replace('/', '\\').Trim('\\');
        string[] blocked =
        [
            @"SAM",
            @"SECURITY",
            @"SYSTEM\CurrentControlSet\Control\SafeBoot",
            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"
        ];

        return blocked.Any(item =>
            normalized.Equals(item, StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith(item + "\\", StringComparison.OrdinalIgnoreCase));
    }

    private static object? ReadCurrent(RegistryChangeRequest request, out bool keyExisted, out bool valueExisted)
    {
        using var baseKey = OpenBaseKey(request.Hive);
        using var key = baseKey.OpenSubKey(request.SubKey, writable: false);
        keyExisted = key is not null;
        if (key is null)
        {
            valueExisted = false;
            return null;
        }

        valueExisted = key.GetValueNames().Contains(request.ValueName, StringComparer.OrdinalIgnoreCase);
        return valueExisted
            ? key.GetValue(request.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
            : null;
    }

    private static RegistryValueKind ReadKind(RegistryChangeRequest request)
    {
        using var baseKey = OpenBaseKey(request.Hive);
        using var key = baseKey.OpenSubKey(request.SubKey, writable: false)
            ?? throw new InvalidOperationException("The registry key disappeared during the transaction.");
        return key.GetValueKind(request.ValueName);
    }

    private static void RestoreBackup(RegistryBackupDocument backup)
    {
        using var baseKey = OpenBaseKey(backup.Hive);
        using var key = baseKey.CreateSubKey(backup.SubKey, writable: true)
            ?? throw new InvalidOperationException("Windows did not provide a writable registry key.");

        if (backup.ValueExisted)
        {
            if (backup.OriginalValue is null || !Enum.TryParse<RegistryValueKind>(backup.OriginalKind, out var kind))
                throw new InvalidDataException("The backup does not contain a valid original value.");

            var original = DeserializeValue(backup.OriginalValue.Value, kind);
            key.SetValue(backup.ValueName, original, kind);
        }
        else
        {
            key.DeleteValue(backup.ValueName, throwOnMissingValue: false);
        }

        if (backup.ValueExisted)
        {
            var restored = key.GetValue(backup.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (!ValuesEqual(restored, DeserializeValue(backup.OriginalValue!.Value, Enum.Parse<RegistryValueKind>(backup.OriginalKind!))))
                throw new InvalidOperationException("The original registry value could not be verified after restore.");
        }
        else if (key.GetValueNames().Contains(backup.ValueName, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The newly created registry value could not be removed.");
        }

        if (!backup.KeyExisted && key.ValueCount == 0 && key.SubKeyCount == 0)
        {
            key.Dispose();
            var separator = backup.SubKey.LastIndexOf('\\');
            var parentPath = separator >= 0 ? backup.SubKey[..separator] : string.Empty;
            var leafName = separator >= 0 ? backup.SubKey[(separator + 1)..] : backup.SubKey;
            using var parent = parentPath.Length == 0 ? baseKey : baseKey.OpenSubKey(parentPath, writable: true);
            parent?.DeleteSubKey(leafName, throwOnMissingSubKey: false);
        }
    }

    private static object DeserializeValue(JsonElement json, RegistryValueKind kind) => kind switch
    {
        RegistryValueKind.String or RegistryValueKind.ExpandString => json.GetString() ?? string.Empty,
        RegistryValueKind.DWord => json.GetInt32(),
        RegistryValueKind.QWord => json.GetInt64(),
        RegistryValueKind.Binary => json.Deserialize<byte[]>() ?? [],
        RegistryValueKind.MultiString => json.Deserialize<string[]>() ?? [],
        _ => throw new InvalidDataException($"Unsupported registry backup type: {kind}.")
    };

    private static bool ValuesEqual(object? left, object? right)
    {
        if (left is byte[] leftBytes && right is byte[] rightBytes)
            return leftBytes.SequenceEqual(rightBytes);
        if (left is string[] leftStrings && right is string[] rightStrings)
            return leftStrings.SequenceEqual(rightStrings, StringComparer.Ordinal);
        return Equals(left, right);
    }

    private static string FormatValue(object? value) => value switch
    {
        null => "(value not set)",
        byte[] bytes => Convert.ToHexString(bytes),
        string[] strings => string.Join(", ", strings),
        _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty
    };

    private static RegistryKey OpenBaseKey(RegistryHiveTarget hive) =>
        RegistryKey.OpenBaseKey(hive == RegistryHiveTarget.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Default);

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
