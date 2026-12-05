namespace _360Tweaks.Models;

public sealed record SystemSnapshot(
    string OperatingSystem,
    string DeviceName,
    string Processor,
    int LogicalProcessors,
    double TotalMemoryGb,
    double AvailableMemoryGb,
    string SystemDrive,
    double DriveFreeGb,
    double DriveTotalGb,
    bool Is64Bit,
    DateTime CapturedAt);
