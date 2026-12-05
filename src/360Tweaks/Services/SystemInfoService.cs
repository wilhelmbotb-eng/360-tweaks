using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using _360Tweaks.Models;

namespace _360Tweaks.Services;

public static class SystemInfoService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private sealed class MemoryStatus
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatus>();
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

    public static SystemSnapshot Capture()
    {
        var processor = ReadRegistryString(
            Registry.LocalMachine,
            @"HARDWARE\DESCRIPTION\System\CentralProcessor\0",
            "ProcessorNameString") ?? Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Unavailable";

        var memory = new MemoryStatus();
        var memoryRead = OperatingSystem.IsWindows() && GlobalMemoryStatusEx(memory);
        var driveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        var drive = new DriveInfo(driveRoot);

        return new SystemSnapshot(
            $"{Environment.OSVersion.VersionString} (build {Environment.OSVersion.Version.Build})",
            Environment.MachineName,
            processor.Trim(),
            Environment.ProcessorCount,
            memoryRead ? ToGb(memory.TotalPhysical) : 0,
            memoryRead ? ToGb(memory.AvailablePhysical) : 0,
            driveRoot,
            drive.IsReady ? ToGb((ulong)drive.AvailableFreeSpace) : 0,
            drive.IsReady ? ToGb((ulong)drive.TotalSize) : 0,
            Environment.Is64BitOperatingSystem,
            DateTime.Now);
    }

    private static string? ReadRegistryString(RegistryKey root, string path, string name)
    {
        try
        {
            using var key = root.OpenSubKey(path, writable: false);
            return key?.GetValue(name)?.ToString();
        }
        catch (UnauthorizedAccessException) { return null; }
        catch (System.Security.SecurityException) { return null; }
    }

    private static double ToGb(ulong bytes) => Math.Round(bytes / 1024d / 1024d / 1024d, 1);
}
