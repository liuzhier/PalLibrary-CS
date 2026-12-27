#nullable disable
using System.Runtime.InteropServices;

namespace PalLib;

/// <summary>
/// 【作用】InitCD / PlayAvi 使用的唯一 kernel32 调用：GetDriveTypeA，用于遍历盘符查找 CD-ROM（DRIVE_CDROM == 5）。
/// </summary>
internal static class Drive
{
    /// <summary>GetDriveType 返回值：CD-ROM 驱动器。</summary>
    public const uint CdRom = 5;

    [DllImport("kernel32.dll", EntryPoint = "GetDriveTypeW", CharSet = CharSet.Unicode)]
    private static extern uint GetDriveType(string rootPathName);

    /// <summary>
    /// 【作用】查询根路径的驱动器类型（GetDriveTypeA("X:\\")）。
    /// </summary>
    /// <param name="rootPathName">根路径，例如 "D:\\"。</param>
    /// <returns>
    /// 【返回值】Win32 驱动器类型；CD-ROM 为 <see cref="CdRom"/>（5）。非 Windows 上 DllImport 不可用。
    /// </returns>
    public static uint GetDriveTypeOf(string rootPathName) => GetDriveType(rootPathName);
}
