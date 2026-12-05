namespace _360Tweaks.Models;

public sealed record PowerPlanOption(string Id, string Name, bool IsActive);

public sealed record PowerPlanOperationResult(
    bool Success,
    string Message,
    string? BackupId);

internal sealed record PowerPlanBackupDocument(
    int SchemaVersion,
    string BackupId,
    DateTime CreatedUtc,
    string PreviousPlanId,
    string TargetPlanId);
