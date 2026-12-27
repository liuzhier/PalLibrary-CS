#nullable disable
using System.Runtime.InteropServices;

namespace PalLib;

/// <summary>
/// The one kernel32 call InitCD and PlayAvi make: GetDriveTypeA, used to walk
/// the drive letters looking for a CD-ROM (DRIVE_CDROM == 5).
/// </summary>
internal static class Drive
{
    public const uint CdRom = 5;

    [DllImport("kernel32.dll", EntryPoint = "GetDriveTypeW", CharSet = CharSet.Unicode)]
    private static extern uint GetDriveType(string rootPathName);

    /// <summary>GetDriveTypeA("X:\\"); the argument is always a root path here.</summary>
    public static uint GetDriveTypeOf(string rootPathName) => GetDriveType(rootPathName);
}
