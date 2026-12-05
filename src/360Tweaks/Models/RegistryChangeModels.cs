using Microsoft.Win32;
using System.Text.Json;

namespace _360Tweaks.Models;

public enum RegistryHiveTarget
{
    CurrentUser,
    LocalMachine
}

public sealed record RegistryChangeRequest(
    string Name,
    string Description,
    RegistryHiveTarget Hive,
    string SubKey,
    string ValueName,
    RegistryValueKind ValueKind,
    object DesiredValue);

public sealed record RegistryChangePreview(
    bool IsValid,
    string Message,
    string CurrentValue,
    string ProposedValue,
    bool RequiresAdministrator,
    string Risk);

public sealed record RegistryChangeResult(
    bool Success,
    string Message,
    string? BackupId,
    string? BackupFile);

internal sealed record RegistryBackupDocument(
    int SchemaVersion,
    string BackupId,
    DateTime CreatedUtc,
    RegistryHiveTarget Hive,
    string SubKey,
    string ValueName,
    bool KeyExisted,
    bool ValueExisted,
    string? OriginalKind,
    JsonElement? OriginalValue,
    string ChangeName);
