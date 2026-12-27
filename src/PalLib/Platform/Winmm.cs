#nullable disable
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PalLib;

/// <summary>
/// winmm shim for the MCI calls PALOLD.DLL makes (mciSendStringA for AVI
/// playback and its "status avi mode" poll).  MCI is an OS service, so it is
/// not part of the rendering layer SDL3 replaced.
/// </summary>
internal static class Winmm
{
    [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder returnString, int returnLength, IntPtr hwndCallback);

    /// <summary>
    /// mciSendStringA(command, buffer, returnLength, 0) with an empty string when
    /// MCI reports an error.  The ANSI and wide entry points differ only in the
    /// character width of the return buffer.
    /// </summary>
    public static string SendString(string command, int returnLength)
    {
        var buffer = new StringBuilder(returnLength > 0 ? returnLength : 1);
        var result = mciSendString(command, buffer, returnLength, IntPtr.Zero);
        return result == 0 ? buffer.ToString() : string.Empty;
    }

    /// <summary>
    /// mciSendStringA(command, 0, 0, 0) -- the form PlayAvi uses for every
    /// command it sends, returning the MCI error code the branches test.
    /// </summary>
    public static int SendCommand(string command) => mciSendString(command, null, 0, IntPtr.Zero);
}
